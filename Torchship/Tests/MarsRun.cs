// The yard on the ground at Port Yangshan on Mars (DockModel.Mars), in the same stand-in game as YardsRun.cs: what differs there, which is
// weight, air, the ground under the deck and the port it is a level of. All else is the code Huygens Drydock's sections check.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ostranauts.Core;
using Ostranauts.Core.Models;
using Ostranauts.ShipGUIs.MFD;
using Ostranauts.Ships.Comms;
using UnityEngine;

internal static partial class YardsRun
{
    private static Ship mtrs, sub;

    /// <summary>A part made, named, turned and put aboard, with a body the game can ask where it is.</summary>
    private static CondOwner Fitted(string kind, string name, float x, float y, float turned, Ship to)
    {
        CondOwner co = Bodied(Thing(kind));
        DataHandler.mapCOs.Remove(co.strID); WatchTests.Set(co, "_strID", name); DataHandler.mapCOs[name] = co;
        co.tf.position = new Vector3(x, y, 0f);
        co.Item.fLastRotation = turned; co.tf.rotation = Quaternion.Euler(0f, 0f, turned);
        to.AddCO(co, true);
        return co;
    }

    /// <summary>The level as its file has it, with its docking port, and the player's ship of ten by six near it, neither docked: as section K has them at Huygens.</summary>
    private static Ship Moorable(out CondOwner stands, out CondOwner primary) { return Moorable(out stands, out primary, 14, 24); }

    /// <summary>The same with a grid of so many tiles, bare but for the same hull: all that the game's classes go by.</summary>
    private static Ship Moorable(out CondOwner stands, out CondOwner primary, int cols, int rows)
    {
        dock = Dock();
        JsonShip js = DataHandler.dictShips[File];
        JsonItem port = js.aItems.First(i => i.strName.StartsWith("ItmDockSys", StringComparison.Ordinal));
        WatchTests.Set(dock, "aDockingPorts", new List<string>());
        stands = Fitted(port.strName, "berth-1", port.fX, port.fY, port.fRotation, dock);
        dock.json = new JsonShip { strName = Id, strRegID = Id, aItems = new JsonItem[0] };
        Ship hers = Berth(Deck<Ship>("MINE", cols, rows, 200f - (cols - 14) / 2, 100f + (rows - 24) / 2), false, false);
        hers.json = new JsonShip { strName = "MINE", strRegID = "MINE", aItems = new JsonItem[0] };
        WatchTests.Set(hers, "aDockingPorts", new List<string>());
        primary = Fitted("ItmDockSys02Closed", "hers-1", 206f, 90.5f, 0f, hers);
        for (int i = 0; i < 60; i++) { CondOwner w = Bodied(Thing("ItmWallTSDO01")); w.tf.position = new Vector3(202f + i % 10, 89f - i / 10, 0f); hers.AddCO(w, true); }
        foreach (Ship s in new[] { dock, hers }) AccessTools.Property(typeof(Ship), "objSS").SetValue(s, Orbit(s == dock), null);
        foreach (Ship x in new[] { dock, hers }) foreach (Tile t in x.aTiles) WatchTests.Set(t.coProps, "_objShip", x);
        return hers;
    }

    private static void Books() { AccessTools.Method(typeof(Ledger), "Init").Invoke(null, AccessTools.Method(typeof(Ledger), "Init").GetParameters().Select(x => (object)null).ToArray()); }

    private static readonly string[] MarsKiosks = { "ItmTsKioskHull", "ItmTsKioskRefit" }, MarsLists = { "ItmTsYardHull", "ItmTsYardRefit" };

    /// <summary>Whether anything of the yard on the ground is in the game's lists: its level, its deck, its stop, its counters.</summary>
    private static bool Traces()
    {
        return DataHandler.dictShips.ContainsKey("Station_TsMars") || DataHandler.dictCOs.ContainsKey("ItmTsDeckMars") || DataHandler.dictItemDefs.ContainsKey("ItmTsDeckMars") || DataHandler.dictTransit != null && DataHandler.dictTransit.ContainsKey("MTRS|")
            || MarsKiosks.Any(DataHandler.dictCOOverlays.ContainsKey) || MarsLists.Any(DataHandler.dictLoot.ContainsKey) || DataHandler.dictGUIPropMaps.ContainsKey("TraderTsYardHull");
    }

    private static void Define() { foreach (string t in new[] { "Yards", "Drydock" }) torch.GetType("Torchship." + t, true).GetMethod("Define", Any).Invoke(null, null); }

    /// <summary>A yard still being drawn leaves no trace in anybody's game. Both are in play now, so this one stands in for the next, before anything of it is made.</summary>
    private static void Drawn()
    {
        Type model = torch.GetType("Torchship.DockModel", true);
        object mars = model.GetField("Mars", Any).GetValue(null);
        Check("both yards are in play", ((Array)model.GetField("All", Any).GetValue(null)).Cast<object>().All(d => (bool)model.GetField("InPlay", Any).GetValue(d)));
        WatchTests.Set(mars, "InPlay", false);
        Dictionary<string, JsonTransit> table = DataHandler.dictTransit;
        DataHandler.dictTransit = new Dictionary<string, JsonTransit>(); EquipmentTests.Read(new[] { roots0 }, "transit", DataHandler.dictTransit);
        Define();
        Check("one that is not leaves nothing in the game's lists: no level, no deck, no stop, no counter", !Traces() && DataHandler.dictShips.ContainsKey("Station_TsHuygens"));
        WatchTests.Set(mars, "InPlay", true);
        Define();
        Check("and in play it has them all", MarsKiosks.All(DataHandler.dictCOOverlays.ContainsKey) && MarsLists.All(DataHandler.dictLoot.ContainsKey) && DataHandler.dictShips.ContainsKey("Station_TsMars") && DataHandler.dictCOs.ContainsKey("ItmTsDeckMars") && DataHandler.dictTransit.ContainsKey("MTRS|"));
        DataHandler.dictTransit = table;
    }

    private static void Ground()
    {
        Console.WriteLine("N. The yard on the ground at Port Yangshan (the game's own weight, air, docking, replies and trains)");
        Type model = torch.GetType("Torchship.DockModel", true), yard_ = torch.GetType("Torchship.Drydock", true), berth = torch.GetType("Torchship.OpenBerth", true), deckOf = torch.GetType("Torchship.DrydockDeck", true);
        object mars = model.GetField("Mars", Any).GetValue(null);
        yard_.GetMethod("Define", Any).Invoke(null, null);        // its stop: the game's timetable is read in only now
        Id = "MTRS|Drydock"; File = "Station_TsMars";
        real = true;
        JsonShip js = DataHandler.dictShips[File];
        List<string> unknown = js.aItems.Where(i => i.strName != "Compartment" && Base(i.strName) == null).Select(i => i.strName).Distinct().ToList();
        // The suit locker and the tool rack are Able Spacer's, which is not in this stand-in game. A game without it leaves them out (Ship.CreatePart).
        string[] spacer = { "ItmAsEvaLocker01", "ItmAsToolRack01" };
        Check("its ship file is read by the game's own reader, and every part in it is one the game or the mod has, or one of Able Spacer's two", js.aItems.Length > 1000 && js.aZones.Length == 3 && unknown.OrderBy(x => x).SequenceEqual(spacer), List(unknown));
        Func<string, int> of = k => js.aItems.Count(i => i.strName == k);
        Check("four bunks with a locker each, two washrooms of a toilet and a sink, a fridge, coffee, two terminals and a charger for suit batteries", of("ItmBed01") == 4 && of("ItmStorageBin2x101") == 4 && of("ItmToilet01") == 2 && of("ItmSink01Station") == 2 && of("ItmFridge01") == 1 && of("ItmVendingMachineCoffee") == 1 && of("ItmTerminal01") == 2 && of("ItmChargerBattEVA") == 1);
        string[] ours = MarsKiosks, lists = MarsLists;
        Check("one kiosk for the trains, none for the lifts, and one of each counter", js.aItems.Count(i => i.strName.StartsWith("ItmKioskTransit", StringComparison.Ordinal)) == 1 && of("ItmKioskTransit02") == 1 && ours.All(k => of(k) == 1));
        Stocked(ours, lists);

        // The sky of a new game, and the port where the game puts it: on Mars, at its radius.
        Dictionary<string, JsonStarSystemSave> skies = new Dictionary<string, JsonStarSystemSave>();
        EquipmentTests.Read(new[] { roots0 }, "star_systems", skies);
        CondOwner stands, primary;
        Ship hers = Moorable(out stands, out primary);
        mtrs = Place("MTRS", true, true); sub = Place("MTRS_SUB", true, false);
        foreach (Ship s in new[] { mtrs, sub }) AccessTools.Property(typeof(Ship), "objSS").SetValue(s, Orbit(true), null);
        mtrs.Classification = Ship.TypeClassification.GroundStation; sub.Classification = Ship.TypeClassification.Skyscraper;
        stars = Sky(mtrs, sub, dock, hers);
        WatchTests.Set(stars, "dictShipOwners", new Dictionary<string, string> { { "MTRS", "Xinhua" }, { "MINE", "player" } });
        foreach (string f in new[] { "aBOs", "dictBOHierarchy" }) WatchTests.Set(stars, f, Activator.CreateInstance(typeof(StarSystem).GetField(f, Any).FieldType));
        WatchTests.Set(stars, "fGravAccelConstant", 2E-44f);
        MethodInfo body = typeof(StarSystem).GetMethod("SpawnBO", Any);
        foreach (JsonSpawnBodyOrbit b in skies["NewGame"].aSpawnBodies) body.Invoke(stars, new object[] { b });
        StarSystem.fEpoch = 65627498854.0;
        foreach (BodyOrbit b in stars.aBOs.Values) b.UpdateTime(StarSystem.fEpoch);
        BodyOrbit planet = stars.aBOs["Mars"];
        double au = 149597870.7;
        foreach (Ship s in new[] { mtrs, sub, dock, hers }) { s.objSS.vPosx = planet.dXReal + planet.fRadiusKM / au; s.objSS.vPosy = planet.dYReal; }
        foreach (Ship s in new[] { dock, hers }) { FieldInfo path = AccessTools.Field(typeof(ShipSitu), "aPathRecent"); path.SetValue(s.objSS, Activator.CreateInstance(path.FieldType)); }
        // As Drydock.Open makes it.
        dock.Classification = Ship.TypeClassification.GroundStation; dock.objSS.bGrounded = true;

        // The train, the port's page and its bill.
        WatchTests.Set(player, "_objShip", hers); mine = hers;
        AccessTools.Field(typeof(CrewSim), "aLoadedShips").SetValue(null, new List<Ship> { hers, dock });
        Func<string, string, List<string>> stops = (id, kind) =>
        {
            CondOwner kiosk = Thing(kind); WatchTests.Set(kiosk, "_objShip", stars.GetShipByRegID(id));
            return DataHandler.GetTransitConnections(id).GetConnectionsForKiosk(kiosk).Where(c => !c.bHide).Select(c => c.strLabelNameOptional + " > " + c.strTargetRegID).ToList();
        };
        string train = DataHandler.dictShips["Station_MTRS"].aItems.Select(i => i.strName).Distinct().First(n => n.StartsWith("ItmKioskTransit", StringComparison.Ordinal) && !DataHandler.GetCondTrigger("TIsTransitLift").Triggered(Thing(n)));
        string up = DataHandler.dictShips["Station_MTRS"].aItems.Select(i => i.strName).Distinct().First(n => n.StartsWith("ItmKioskTransit", StringComparison.Ordinal) && DataHandler.GetCondTrigger("TIsTransitLift").Triggered(Thing(n)));
        const string Own = "ItmKioskTransit02";
        Console.WriteLine("    the train there goes to: " + string.Join("; ", stops(Id, Own).ToArray()));
        Check("the port's kiosk for the trains has one stop for it, and neither the port's lift nor the district's has any", stops("MTRS", train).Count(x => x == "Crane Three Drydock > " + Id) == 1 && !stops("MTRS", up).Concat(stops("MTRS_SUB", Lift)).Any(x => x.Contains(Id)), List(stops("MTRS", train)) + " | " + List(stops("MTRS", up)) + " | " + List(stops("MTRS_SUB", Lift)));
        Check("its own goes to Tharsis Landing and nowhere else, and shows where it is", stops(Id, Own).OrderBy(x => x).SequenceEqual(new[] { "Crane Three Drydock > " + Id, "Tharsis Landing > MTRS" }), List(stops(Id, Own)));
        foreach (string there in new[] { "MTAM_LZ", "MLAB" }) if (stars.GetShipByRegID(there) == null) stars.dictShips[there] = Place(there, true, false);
        Check("nor does it stand at the train's other stops", new[] { "MTAM_LZ", "MLAB" }.All(id => stops(id, train).Any(x => x.EndsWith("> MTRS", StringComparison.Ordinal)) && !stops(id, train).Any(x => x.Contains(Id))));
        foreach (string there in new[] { "MTAM_LZ", "MLAB" }) stars.dictShips.Remove(there);
        Func<string, string, string> lands = (id, kind) =>
        {
            CondOwner kiosk = Thing(kind); WatchTests.Set(kiosk, "_objShip", stars.GetShipByRegID(id));
            return DataHandler.GetTransitConnections(id).GetConnectionsForKiosk(kiosk).First(c => c.strTargetRegID != id && (c.strTargetRegID == Id || id == Id)).ctKioskDestination;
        };
        Check("whoever takes it, either way, arrives at the kiosk for the trains", DataHandler.GetCondTrigger(lands("MTRS", train)).Triggered(Thing(Own)) && DataHandler.GetCondTrigger(lands(Id, Own)).Triggered(Thing(train)) && !DataHandler.GetCondTrigger(lands(Id, Own)).Triggered(Thing(up)));
        Check("the game's computer characters and its own search for a way out find the port from there, and never the yard", DataHandler.GetTransitConnections(Id).aConnections.Select(c => c.strTargetRegID).SequenceEqual(new[] { "MTRS" }) && DataHandler.dictTransit.Where(t => t.Key.StartsWith("MT", StringComparison.Ordinal) || t.Key == "MLAB").All(t => t.Value.aConnections.All(c => c.strTargetRegID != Id)));
        Check("crew left at the port or the yard find their own way to the other; from Heifei there is no straight way, as the game has none from there to the train's other stops", JsonTransit.IsTransitConnected("MTRS", Id) && JsonTransit.IsTransitConnected(Id, "MTRS") && !JsonTransit.IsTransitConnected(Id, "MTRS_SUB") && !JsonTransit.IsTransitConnected("MTRS_SUB", Id)
            && !JsonTransit.IsTransitConnected("MTAM_LZ", "MTRS_SUB") && !JsonTransit.IsTransitConnected("SVIR", Id));
        Check("Huygens Drydock's lift is as it was", DataHandler.GetTransitConnections("SVIR").GetConnectionsForKiosk(((Func<CondOwner>)(() => { CondOwner k = Thing(Lift); WatchTests.Set(k, "_objShip", cassini); return k; }))()).All(c => c.strTargetRegID != Id));
        object page = FormatterServices_(typeof(MFDComms));
        Interaction reply = DataHandler.GetInteraction("STATIONMultiDockingStartAllow");
        reply.aInverse = reply.aInverse.Where(x => x.Contains("|")).ToArray();
        List<string> offers = ((List<Interaction>)AccessTools.Method(typeof(MFDComms), "BuildInvIas").Invoke(page, new object[] { reply, mtrs.ShipCO })).Select(i => i.strTitle).ToList();
        Console.WriteLine("    Port Yangshan's reply offers: " + string.Join("; ", offers.ToArray()));
        Check("asked for a dock, Port Yangshan offers itself and the yard's two ways to lie", offers.Count == 3 && offers.Contains("Crane Three corridor, $3,500+$250/h") && offers.Contains("Crane Three open berth, suits, $3,500+$250/h") && offers.All(o => o.Length <= 44), List(offers));
        WatchTests.Set(stars, "_messagesEnRoute", new Dictionary<string, ShipMessage>());
        Interaction yes = DataHandler.GetInteraction("SHIPMultiDockSelectAllow"); yes.objUs = dock.ShipCO; yes.objThem = hers.ShipCO;
        string words = dock.Comms.SendMessage(yes, "").MessageText;
        Console.WriteLine("    and the yard answers: " + words);
        Check("the answer gives its class, both its charges and whose fees come on top", words.EndsWith("We take ships up to Ceresmax. The berth charge is $3,500 and $250 an hour, on top of Port Yangshan's docking fees.", StringComparison.Ordinal));
        Check("the nearest station is the port, never the yard, and computer ships are not given it to fly to", stars.GetNearestStation(dock.objSS.vPosx, dock.objSS.vPosy).strRegID == "MTRS" && !stars.GetStations().Contains(dock) && stars.GetStations().Contains(mtrs));

        // Docking, either way, with weight and ground.
        Ostranauts.Trading.MarketManager markets = WatchTests.Alive<Ostranauts.Trading.MarketManager>();
        AccessTools.Field(typeof(MonoSingleton<Ostranauts.Trading.MarketManager>), "_instance").SetValue(null, markets); WatchTests.Set(markets, "_market", new Dictionary<string, Ostranauts.Trading.ShipMarket>());
        GUIStationRefuel.dictPrices = new Dictionary<string, float> { { "rowFuelConnect", 28.8f }, { "rowLifeExchange", 112.33f }, { "rowPowerHookup", 28.8f }, { "rowDock", 28.8f }, { "rowDockFacilities", 11.83f } };
        Harmony h = new Harmony("test.ground");
        foreach (string n in new[] { "DamageOverTime", "Sparks", "UpdateCrewSkills", "CalculateLiftDrag", "CheckRoomPressure", "PostUpdate", "GravApplyCrew", "CreateRooms", "UpdatePower", "CheckLocks", "UpdateSensors", "CheckTargets", "CheckTowingBraces" })
            h.Patch(AccessTools.Method(typeof(Ship), n), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)) { priority = Priority.Last });
        h.Patch(AccessTools.Method(typeof(TileUtils), "EVAFallAwayCheck"), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        h.Patch(AccessTools.Method(typeof(ShipSitu), "TimeAdvance"), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        h.Patch(AccessTools.Method(typeof(AudioManager), "PlayCreakAudio"), new HarmonyMethod(typeof(Stubs).GetMethod("Skip", Any)));
        CrewSim.bPoolShipUpdates = true;
        MethodInfo tick = typeof(StarSystem).GetMethod("UpdateShip", Any);
        Func<Ship, double> weight = s => { s.objSS.BOGreatestGrav = planet; s.objSS.BOClosest = planet; tick.Invoke(stars, new object[] { 0.1, s }); return s.Gravity; };
        MethodInfo holds = berth.GetMethod("Holds", Any);
        string owes = "MTRS" + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        mtrs.objSS.bIsRegion = true;
        Func<List<LedgerLI>> bill = () => Ledger.GetUnpaidLIs(owes, "player", null, false, "MINE");
        Func<bool> footing = () =>
        {
            // Bare tiles: the ring round her hull, and the deck.
            Tile beside = hers.aTiles[2], pad = dock.aTiles[60 * dock.nCols + 10];
            return new[] { beside, pad }.All(t => t.coProps.mapConds.Count == 0 && !t.IsEvaTileWithGravitation() && !Tile.IsFloatTile(t));
        };
        foreach (string way in new[] { "berth-1", "berth-1~open" })
        {
            bool open = way.Contains("open");
            string where = open ? "in the open berth" : "at the corridor";
            deckOf.GetField("laid", Any).SetValue(null, null);
            Grounds.Clear();
            deckOf.GetMethod("Lay", Any).Invoke(null, new object[] { dock });
            Books();
            hers.objSS.bGrounded = false;
            hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = way };
            Ship at = CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
            Check(where + ": she lies there, billed $3,500 over the port's own fees, to Port Yangshan", at == dock && (bool)holds.Invoke(null, new object[] { hers }) == open && bill().Count(l => l.strDesc == "Crane Three Drydock: berth charge" && l.fAmount == 3500f) == 1 && bill().Count > 1, bill().Count + " lines");
            double g = weight(hers), there = weight(dock);
            Console.WriteLine("    " + where + ": " + g.ToString("0.000") + " g aboard her, " + there.ToString("0.000") + " g on the level");
            Check("  the game gives her Mars's weight, and the level", Math.Abs(g - 0.38) < 0.01 && Math.Abs(there - 0.38) < 0.01);
            Check("  she is on the ground: crew and goods on the bare tiles round her and on the pad stand, and do not fall away", hers.objSS.bGrounded && dock.objSS.bGrounded && footing());
            hers.objSS.bGrounded = false;
            Check("  which without that mark they would, by the game's own rule", hers.aTiles[2].IsEvaTileWithGravitation());
            foreach (bool herFirst in new[] { true, false })
            {
                foreach (Ship x in new[] { hers, dock }) { WatchTests.Set(x, "aDocked", new Dictionary<string, Ship>()); x.ResetDockedCache(); x.objSS._dockGroup = null; x.objSS.bGrounded = false; }
                (herFirst ? hers : dock).InitDocking(Ship.Loaded.Full);
                Check("  loaded from a save, " + (herFirst ? "the player aboard her" : "the player on the level") + ", the same", (bool)holds.Invoke(null, new object[] { hers }) == open && hers.objSS.bGrounded && dock.objSS.bGrounded && Math.Abs(weight(hers) - 0.38) < 0.01 && footing());
            }
            CrewSim.UndockShip(hers, dock, false);
            Check("  undocked she is off the ground and the level is still on it", !hers.IsDocked() && !hers.objSS.bGrounded && dock.objSS.bGrounded);
        }

        // The deck over the game's own ground.
        List<Vector3> regolith = Grounds.Where(x => x.Key == "RegolithMars01").Select(x => x.Value.TF.position).ToList();
        Transform pad_ = Grounds.Single(x => x.Key == "ItmTsDeckMars").Value.TF;
        Check("the pad lies on 25 pieces of the game's own ground, edge to edge, the middle one under its middle", regolith.Count == 25 && regolith.All(v => regolith.Count(o => Math.Abs(Math.Abs(o.x - v.x) + Math.Abs(o.y - v.y) - 120f) < 0.01) >= 2) && regolith.Any(v => Math.Abs(v.x - pad_.position.x) < 1f && Math.Abs(v.y - pad_.position.y) < 1f));
        Check("the ground is under the pad and the pad under every floor", DataHandler.dictItemDefs[DataHandler.dictCOs["RegolithMars01"].strItemDef].fZScale < DataHandler.dictItemDefs["ItmTsDeckMars"].fZScale && DataHandler.dictItemDefs["ItmTsDeckMars"].fZScale < DataHandler.dictItemDefs["ItmTsBridge"].fZScale, DataHandler.dictItemDefs[DataHandler.dictCOs["RegolithMars01"].strItemDef].fZScale + " " + DataHandler.dictItemDefs["ItmTsDeckMars"].fZScale);
        PathResult ok = new PathResult(true);
        Tile far = dock.aTiles[100 * dock.nCols + 10], off = dock.aTiles[24 * dock.nCols + 3];
        Check("crew walk on the pad, and on the bare ground beside it too", far.IsWalkable(player, ok) && off.IsWalkable(player, ok) && !Tile.IsFloatTile(off));
        CondOwner crate = Thing("ItmCrate01"); Vector3 lies; WatchTests.Set(crate.Item, "_co", crate);
        int n0 = dock.nCols;
        Check("goods can be put down there", TileUtils.TryFitItem(crate.Item, dock, new JsonZone { aTiles = new[] { 72 * n0 + 16, 72 * n0 + 17, 71 * n0 + 16, 71 * n0 + 17 }, strRegID = Id }, out lies));

        // The pad's one picture, from the game's own files as the mod reads them.
        Torchship.DeckModel sheet = new Torchship.DeckModel(new System.IO.StreamReader(torch.GetManifestResourceStream("TsMarsDeck.txt")).ReadToEnd());
        List<string> lack = new List<string>();
        Func<string, KeyValuePair<int, byte[]>> art = n => { if (!System.IO.File.Exists(roots0 + "/../images/" + n + ".png")) lack.Add(n); return new KeyValuePair<int, byte[]>(16, Enumerable.Repeat((byte)255, 1024).ToArray()); };
        JsonItemDef under = DataHandler.dictItemDefs[DataHandler.dictCOs[sheet.Ground].strItemDef];
        sheet.GroundPicture = under.strImg; sheet.GroundRelief = under.strImgNorm;
        // Ground whose every pixel says where in its picture it is.
        int across = sheet.GroundTiles * 16;
        byte[] marked = new byte[4 * across * across];
        for (int i = 0; i < across * across; i++) { int gx = i % across, gy = i / across; marked[4 * i] = (byte)gx; marked[4 * i + 1] = (byte)gy; marked[4 * i + 2] = (byte)(gx / 256 * 16 + gy / 256); marked[4 * i + 3] = 255; }
        Func<string, KeyValuePair<int, byte[]>> plates_ = art;
        art = n => { KeyValuePair<int, byte[]> got = plates_(n); return n == under.strImg || n == under.strImgNorm ? new KeyValuePair<int, byte[]>(across, marked) : got; };
        int bare = sheet.Rows.Sum(r => r.Count(c => c == Torchship.DeckModel.Bare)) * 256;
        foreach (bool norm in new[] { false, true })
        {
            byte[] whole = sheet.Compose(art, norm);
            int wide_ = sheet.Wide * 16, high_ = sheet.High * 16, same = 0;
            for (int i = 0; i < wide_ * high_; i++)
            {
                int x = i % wide_, y = i / wide_, gx = x + across / 2 - wide_ / 2, gy = y + across / 2 - high_ / 2;
                if (sheet.Rows[y / 16][x / 16] == Torchship.DeckModel.Bare && whole[4 * i] == (byte)gx && whole[4 * i + 1] == (byte)gy && whole[4 * i + 2] == (byte)(gx / 256 * 16 + gy / 256)) same++;
            }
            Check("the pad's " + (norm ? "relief" : "picture") + " is made of pictures the game has, clear nowhere, and where it has no plate it is the ground that lies there", lack.Count == 0 && bare > 0 && same == bare && Enumerable.Range(0, whole.Length / 4).All(i => whole[4 * i + 3] == 255), same + " of " + bare + " " + string.Join(", ", lack.Distinct().ToArray()));
        }

        // Building out, from the corridor.
        hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = "berth-1~open" };
        CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        float mid = primary.tf.position.x, bow = primary.tf.position.y;
        Func<string, Ship, float, float, bool> may = (kind, from, x, y) => { CondOwner part = Bodied(Thing(kind)); part.tf.position = new Vector3(x, y, 0f); WatchTests.Set(part.Item, "_co", part); return part.Item.CheckFit(new Vector3(x, y, 0f), from); };
        Vector2 side = new Vector2((float)Math.Floor(mid) + 6, (float)Math.Floor(bow) - 4);
        Check("hull can be ordered out over the pad beside her, by crew aboard and by crew on the pad", new[] { hers, dock }.All(from => may("ItmWallTSDO01", from, side.x, side.y) && may("ItmFloorTSDO01", from, side.x + 3, side.y)));
        hers.RemoveCO(primary);
        Check("and, with her airlock out, ahead of where it stood", new[] { hers, dock }.All(from => may("ItmWallTSDO01", from, (float)Math.Floor(mid) + 4, (float)Math.Floor(bow) + 8)));
        hers.AddCO(primary, true);

        // Buying at any of the port's three levels.
        foreach (Ship s in new[] { mtrs, sub, dock })
            Check("a counter at " + s.strRegID + " offers the player's ship there as a place to send goods to", Ship.GetOwnedDockedShips(player, s, true).Distinct().SequenceEqual(new[] { "MINE" }), List(Ship.GetOwnedDockedShips(player, s, true)));

        // Crew off duty: the game looks for something to do over every ship joined to theirs, moored ones too.
        foreach (string[] use in new[] { new[] { "ItmBed01", "bunk" }, new[] { "ItmToilet01", "toilet" }, new[] { "ItmFridge01", "fridge" }, new[] { "ItmTV01", "screen" }, new[] { "ItmArcadeGame01", "arcade game" }, new[] { "ItmChair01", "stool" }, new[] { "ItmVendingMachineCoffee", "coffee" } })
        {
            JsonItem i = js.aItems.First(x => x.strName == use[0]);
            CondOwner there = Fitted(use[0], "level " + use[0], i.fX + 0f, i.fY, i.fRotation, dock);
            JsonCondOwner kind = Base(use[0]);
            List<string> acts = (kind.aInteractions ?? new string[0]).Where(n => DataHandler.dictInteractions.ContainsKey(n)).ToList();
            List<CondOwner> seen = new List<CondOwner>();
            System.Collections.IEnumerator steps = hers.GetCosDeferred(DataHandler.GetCondTrigger("TIsInstalled"), false, true, false, seen);
            while (steps.MoveNext()) { }
            Check("from the open berth the game's own search finds the level's " + use[1] + " (" + string.Join(", ", acts.Take(3).ToArray()) + ")", seen.Contains(there));
            dock.RemoveCO(there);
        }

        // The air outside, with Ad Aspera's RealHeights off and on.
        CondRule airless = CondRuleOf("DcGasPressure");
        double line = airless.aThresholds[0].fMax, distance = (planet.fRadiusKM + 0.2) / au;
        Assembly ad = typeof(AdAspera.OrbitFrame).Assembly;
        JsonAtmosphere stock = planet.GetAtmosphereAtDistance(distance);
        JsonAtmosphere smooth = (JsonAtmosphere)ad.GetType("AdAspera.SmoothAir", true).GetMethod("At", Any).Invoke(null, new object[] { planet, distance, stock });
        JsonAtmosphere measured = (JsonAtmosphere)ad.GetType("AdAspera.RealAirPatch", true).GetMethod("Real", Any).Invoke(null, new object[] { planet, distance, stock });
        foreach (KeyValuePair<string, JsonAtmosphere> k in new Dictionary<string, JsonAtmosphere> { { "in the game as it is", stock }, { "with Ad Aspera, RealHeights off", smooth }, { "with RealHeights on", measured } })
        {
            Console.WriteLine("    the air outside " + k.Key + ": " + k.Value.GetTotalKPA().ToString("0.000") + " kPa, " + (k.Value.fTemp - 273.15).ToString("0") + " C, " + k.Value.fO2.ToString("0.0000") + " kPa of it oxygen");
            Check(k.Key + " it is there, and so thin that the game counts it as none: under " + line + " kPa", k.Value.GetTotalKPA() > 0.3 && k.Value.GetTotalKPA() < line);
        }
        CrewSim.UndockShip(hers, dock, false);
        h.UnpatchSelf();
        Transponders(hers, stands, primary);
        real = false;
    }
    /// <summary>The yard's two counters: what they are, and what is on their shelves.</summary>
    private static void Stocked(string[] kiosks, string[] lists)
    {
        CondTrigger barter = DataHandler.GetCondTrigger("TIsBarter"), sells = DataHandler.GetCondTrigger("TIsBarterChargen"), spawns = DataHandler.GetCondTrigger("TIsLootSpawnOK");
        JsonCondOwner like = DataHandler.dictCOs["ItmKioskSupplies01"];
        string[] never = { "Gong", "Langdon", "Halcyon", "Osei", "Bellandi" };
        for (int c = 0; c < 2; c++)
        {
            string name = c == 0 ? "The hull counter" : "The refit counter";
            JsonCOOverlay o = DataHandler.dictCOOverlays[kiosks[c]];
            Dictionary<string, string> map = DataHandler.dictGUIPropMaps[o.mapGUIPropMaps.Last()];
            Check(name + " is the game's supply kiosk, sign, name and all, until the yard's style is settled" + (c == 0 ? ", and buys nothing" : ", and takes old equipment as Titan's does"), o.strCOBase == like.strName && o.strNameFriendly == like.strNameFriendly && o.strDesc == like.strDesc && o.strImg == DataHandler.dictItemDefs[like.strItemDef].strImg
                && map["strLoot"] == lists[c] && (map["strLootCTsBuy"] == "TsYardTradeIns") == (c == 1) && (map["strLootBuyDiscount"] == "CONDTsYardTradeIn") == (c == 1));
            Dictionary<string, int> n = Counts(lists[c]);
            List<string> bad = n.Keys.Where(p => Base(p) == null || new[] { barter, sells, spawns }.Any(t => !t.Triggered(Thing(p)))).ToList();
            Check(name + " holds " + n.Values.Sum() + " pieces of " + n.Count + " kinds, each one the game has, shows and sells", bad.Count == 0 && n.Values.Sum() <= 1200, List(bad));
            Func<string, string> words = p => { JsonCOOverlay ov; JsonCondOwner b = Base(p); return DataHandler.dictCOs.ContainsKey(p) || !DataHandler.dictCOOverlays.TryGetValue(p, out ov) ? b.strNameFriendly + " " + b.strDesc : ov.strNameFriendly + " " + ov.strDesc; };
            List<string> theirs = n.Keys.Where(p => never.Any(words(p).Contains) || p.StartsWith("ItmTsRail", StringComparison.Ordinal)).ToList();
            Check(name + " has nothing of Great Gong, Langdon-Phillips, Halcyon-Reyes, Osei-Brandt or Bellandi", theirs.Count == 0, List(theirs));
        }
        Check("everything on both has a picture of its own, not one of the game's stand-ins", StandIns(lists[0]).Concat(StandIns(lists[1])).Count() == 0, List(StandIns(lists[0]).Concat(StandIns(lists[1])).ToList()));
        Dictionary<string, int> hull = Counts(lists[0]), refit = Counts(lists[1]);
        Check("both of the game's dollies are at the hull counter", hull["ItmDolly01"] == 2 && hull["ItmDolly02"] == 1);
        Check("enough there for the smallest 20x30 hull in plain plate, or in Minsheng's: 51 walls, 185 floors, 67 conduits", hull[PlainWall] >= 51 && hull[PlainFloor] >= 185 && hull[Conduit] >= 67
            && hull.Where(p => p.Key.StartsWith("ItmWallMSHG", StringComparison.Ordinal)).Sum(p => p.Value) >= 51 && hull.Where(p => p.Key.StartsWith("ItmFloorMSHG", StringComparison.Ordinal) || p.Key.StartsWith("ItmFloorCross", StringComparison.Ordinal)).Sum(p => p.Value) >= 185);
        Check("nothing of the ring reactor, nor its deuterium tank (docs/RING.md)", !refit.Keys.Concat(hull.Keys).Any(p => p.StartsWith("ItmTsRing", StringComparison.Ordinal) || p.StartsWith("ItmTsDeuterium", StringComparison.Ordinal) || p.StartsWith("ItmFusion", StringComparison.Ordinal)));
        foreach (string p in hull.Keys.Concat(refit.Keys).Distinct().OrderBy(x => x)) Priced.Add(p);
        Console.WriteLine("    prices as paid: " + string.Join("; ", Priced.Select(p => { double v = Thing(p).GetCondAmount("StatBasePrice") * 1.25; return p + " $" + (v * 1.2).ToString("#,0") + " to $" + (v * 1.3).ToString("#,0"); }).ToArray()));
    }
    private static readonly List<string> Priced = new List<string>();

    private static object FormatterServices_(Type t) { return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t); }
    private static CondRule CondRuleOf(string name) { Dictionary<string, CondRule> all = new Dictionary<string, CondRule>(); EquipmentTests.Read(new[] { roots0 }, "condrules", all); return all[name]; }

    // ---------------------------------------------------------------- the transponder service

    /// <summary>At each yard in turn: the game's own radio, account books, search aboard a ship, goods and conditions.</summary>
    private static void Transponders(Ship hers, CondOwner stands, CondOwner primary)
    {
        Radio(hers, "MTRS", "corridor", "berth-1");
        Sizes(mtrs, "Crane Three Drydock", "Ceresmax", 46, 50, 46, 49);
        Hours();
        Id = "SVIR|Huygens"; File = "Station_TsHuygens";
        hers = Moorable(out stands, out primary); mine = hers;
        stars.dictShips = new[] { cassini, yard, dock, hers }.ToDictionary(x => x.strRegID);
        dock.objSS.bIsBO = true; WatchTests.Set(player, "_objShip", hers);
        AccessTools.Field(typeof(CrewSim), "aLoadedShips").SetValue(null, new List<Ship> { hers, dock });
        Radio(hers, "SVIR", "open berth", "berth-1~open");
        Sizes(cassini, "Huygens Drydock", "Titanmax", 50, 60, 50, 59);
    }

    // ---------------------------------------------------------------- so much an hour

    /// <summary>The hourly charge at the yard with a crew floor, through the game's own account books, clock, docking, saving and kiosk sums.</summary>
    private static void Hours()
    {
        Console.WriteLine("Q. $250 an hour at Crane Three Drydock");
        if (DataHandler.dictSettings == null) DataHandler.dictSettings = new Dictionary<string, JsonUserSettings>();
        if (!DataHandler.dictSettings.ContainsKey("UserSettings")) DataHandler.dictSettings["UserSettings"] = new JsonUserSettings { strDateFormat = "YYYY_MM_DD" };        // the game writes the hour by the player's own date format
        const string line = "Crane Three Drydock GUI_REFUEL_SERVICE_FACILITIES: berth and crew quarters", fixedLine = "Crane Three Drydock: berth charge";        // the game's words by their key, as this stand-in gives them
        string account = "MTRS" + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX"), yards = Id + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        CondOwner stands, primary; Ship hers = null;
        Func<List<LedgerLI>> all = () => Ledger.GetUnpaidLIs(null, "player", null, true);
        Func<List<LedgerLI>> running = () => all().Where(l => l.Repeats == LedgerLI.Frequency.Hourly && l.strDesc == line).ToList();
        Func<List<LedgerLI>> due = () => all().Where(l => l.Repeats == LedgerLI.Frequency.OneTime && l.strDesc.StartsWith(line, StringComparison.Ordinal)).ToList();
        Func<int> stock = () => all().Count(l => l.Repeats == LedgerLI.Frequency.OneTime && l.strDesc.StartsWith("GUI_REFUEL_SERVICE_DOCK", StringComparison.Ordinal));
        Dictionary<string, string> owners = (Dictionary<string, string>)AccessTools.Field(typeof(StarSystem), "dictShipOwners").GetValue(stars);
        Action<bool> come = open =>
        {
            hers = Moorable(out stands, out primary); mine = hers;
            stars.dictShips["MINE"] = hers; stars.dictShips[Id] = dock; owners["MINE"] = "player";
            dock.objSS.bIsBO = true; WatchTests.Set(player, "_objShip", hers);
            AccessTools.Field(typeof(CrewSim), "aLoadedShips").SetValue(null, new List<Ship> { hers, dock });
            foreach (Ship s in new[] { hers, dock })
            {
                s.objSS.vPosx = mtrs.objSS.vPosx; s.objSS.vPosy = mtrs.objSS.vPosy;
                FieldInfo path = AccessTools.Field(typeof(ShipSitu), "aPathRecent"); path.SetValue(s.objSS, Activator.CreateInstance(path.FieldType));
            }
            Books();
            hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = open ? "berth-1~open" : "berth-1" };
            CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        };
        // As StarSystem.Update: the clock goes on, and when the hour, shift, day, month or year has changed the books are told of the last step alone.
        Action<double, double> clock = (seconds, step) =>
        {
            for (double t = 0; t < seconds; t += step)
            {
                double was = StarSystem.fEpoch; StarSystem.fEpoch += step;
                Func<Func<double, int>, bool> turned = f => f(was) != f(StarSystem.fEpoch);
                LedgerLI.Frequency? f_ = turned(MathUtils.GetYearFromS) ? LedgerLI.Frequency.Yearly : turned(MathUtils.GetMonthFromS) ? LedgerLI.Frequency.Monthly : turned(MathUtils.GetDayOfYearFromS) ? LedgerLI.Frequency.Daily : turned(MathUtils.GetShiftFromS) ? LedgerLI.Frequency.Shiftly : turned(MathUtils.GetHourFromS) ? LedgerLI.Frequency.Hourly : (LedgerLI.Frequency?)null;
                if (f_ != null) Ledger.ProcessRepeating(step, f_.Value);
            }
        };
        double start = StarSystem.fEpoch;
        foreach (bool open in new[] { false, true })
        {
            string where = open ? "in the open berth" : "at the corridor";
            StarSystem.fEpoch = start;
            come(open);
            Check(where + ": docked, one line runs by the hour, and $3,500 and the first $250 are due to Port Yangshan", running().Count == 1 && running()[0].fAmount == 250f && running()[0].strPayee == account && due().Count == 1 && due()[0].fAmount == 250f && due()[0].strPayee == account && all().Count(l => l.strDesc == fixedLine) == 1, running().Count + " " + due().Count);
            int before = stock();
            clock(3500, 1); int early = due().Count;
            clock(5 * 3600, 0.5);
            Check("  five hours and more of play: $250 for each hour begun, six in all", early == 1 && due().Count == 6 && due().All(l => l.fAmount == 250f) && due().Select(l => l.strDesc).Distinct().Count() == 6, early + " then " + due().Count);
            if (!open) Console.WriteLine("    the game's own hourly dockage over the same time: " + (stock() - before) + " more lines; it bills only hours that are skipped");
            clock(7 * 3600, 7 * 3600);
            Check("  seven hours skipped at once: seven more, and seven more of the game's own", due().Count == 13 && stock() == before + 7, due().Count + " " + (stock() - before));
            clock(5400, 5400); clock(5400, 5400);
            Check("  twice an hour and a half skipped is three more, none lost between", due().Count == 16, due().Count.ToString());
            clock(87658.125 * 2, 30);
            Check("  two days and nights of play, across the odd last hour of each: one for each hour begun", due().Count == 1 + (int)((StarSystem.fEpoch - start) / 3600), due().Count + " in " + ((StarSystem.fEpoch - start) / 3600));

            // Saved and loaded, twice, with the game's own records, and docked again as it does on loading.
            int owed = due().Count; double sum = all().Where(l => l.Repeats == LedgerLI.Frequency.OneTime).Sum(l => l.fAmount);
            for (int i = 0; i < 2; i++)
            {
                // As CrewSim.LoadGame has it: the ships are made and joined while there is no player yet, and the books are read in last.
                JsonLedgerLI[] kept = Ledger.GetJSONSave(); CondOwner who = CrewSim.coPlayer;
                CrewSim.coPlayer = null; Books();
                foreach (Ship x in new[] { hers, dock }) { WatchTests.Set(x, "aDocked", new Dictionary<string, Ship>()); x.ResetDockedCache(); x.objSS._dockGroup = null; }
                (i == 0 ? hers : dock).InitDocking(Ship.Loaded.Full);
                CrewSim.coPlayer = who;
                AccessTools.Method(typeof(Ledger), "Init").Invoke(null, new object[] { kept });
            }
            Check("  saved and loaded twice: still one line, nothing billed again", running().Count == 1 && due().Count == owed && Math.Abs(all().Where(l => l.Repeats == LedgerLI.Frequency.OneTime).Sum(l => l.fAmount) - sum) < 0.01, running().Count + " " + due().Count + " of " + owed);
            clock(3600, 1);
            Check("  and it runs on, one an hour", due().Count == owed + 1, due().Count + " after " + owed);
            AccessTools.Method(typeof(Ship), "AddDockingFees").Invoke(hers, new object[] { dock });
            Check("  a docking the game counts twice starts no second line", running().Count == 1);

            // The kiosk, by the sum and the list it goes by, and the hold on the ship.
            Check("  the kiosk at the yard finds all of it, on the ship's bill", Ledger.GetUnpaidLIs(yards, "player", null, false, "MINE").Count(l => l.strDesc.StartsWith(line, StringComparison.Ordinal)) == due().Count && due().Count > 0);
            foreach (LedgerLI l in Ledger.GetUnpaidLIs(yards, "player", null, false, "MINE")) if (!l.strDesc.StartsWith(line, StringComparison.Ordinal)) Ledger.PayLI(l);
            bool held = Ledger.HasUnpaidDockingFees(Id, player);
            foreach (LedgerLI l in Ledger.GetUnpaidLIs(yards, "player", null, false, "MINE")) Ledger.PayLI(l);
            Check("  with everything else paid it holds her, and paid it does not", held && !Ledger.HasUnpaidDockingFees(Id, player) && running().Count == 1);
            clock(3600, 1);
            Check("  stay another hour and there is $250 more to pay", due().Count == 1 && Ledger.HasUnpaidDockingFees(Id, player));

            CrewSim.UndockShip(hers, dock, false);
            clock(3600 * 3, 1); clock(3600 * 9, 3600 * 9);
            Check("  undocked, the line is gone and nothing more falls due; the hour owed is still owed", running().Count == 0 && due().Count == 1 && !all().Any(l => l.Repeats != LedgerLI.Frequency.OneTime), running().Count + " " + due().Count);
        }

        // The ways out that are no departure.
        come(false); int first = due().Count;
        owners["MINE"] = "somebody"; WatchTests.Set(player, "_objShip", dock);
        clock(3600 * 2, 1);
        Check("sold where she lies, the hours after it are not the player's", running().Count == 0 && due().Count == first);
        come(false); WatchTests.Set(player, "_objShip", dock);
        clock(3600 * 2, 1);
        Check("theirs, with the player out on the level, she is charged for", running().Count == 1 && due().Count == 2);
        hers.bDestroyed = true;
        clock(3600 * 2, 3600 * 2);
        Check("lost at the berth, no more", running().Count == 0 && due().Count == 2);
        come(false); stars.dictShips.Remove("MINE");
        clock(3600 * 2, 1);
        Check("and gone from the game's list of ships, the same", running().Count == 0 && due().Count == 1);
        stars.dictShips["MINE"] = hers;
        come(true); CrewSim.UndockShip(hers, dock, false); int once = due().Count;
        StarSystem.fEpoch += 60; hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = "berth-1" };
        CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        Check("back again, one line runs, and a first hour is due for each visit", running().Count == 1 && once == 1 && due().Count == 2);
        CrewSim.UndockShip(hers, dock, false);
        // With the mod taken out: the line's own words are what the game looks for as a ship undocks.
        string words = (string)AccessTools.Method(torch.GetType("Torchship.DockModel", true), "HourlyLine").Invoke(torch.GetType("Torchship.DockModel", true).GetField("Mars", Any).GetValue(null), new object[] { "Facilities Fee (/hr)" });
        Console.WriteLine("    its line in the books: " + words);
        Check("its line has the words by which the game itself ends an hourly charge, so it would end without the mod", words == "Crane Three Drydock Facilities Fee (/hr): berth and crew quarters");
        StarSystem.fEpoch = start;
    }

    // ---------------------------------------------------------------- how large a ship a yard takes

    private static BepInEx.Configuration.ConfigEntry<bool> limits;

    /// <summary>The game's classes, at the last count of tiles in each and the first past it.</summary>
    private static void Classes()
    {
        MethodInfo of = torch.GetType("Torchship.DockModel", true).GetMethod("ClassOf", Any), rate = AccessTools.Method(typeof(Ship), "CalculateRating");
        string[] names = { "Small", "Medium", "Lunamax", "Ceresmax", "Titanmax", "Very Large", "Ultra Large" };
        int[] past = { 250, 900, 1600, 2300, 3000, 3700 };
        List<string> bad = new List<string>();
        for (int i = 0; i < past.Length; i++)
            foreach (int more in new[] { -1, 0 })
                if ((string)of.Invoke(null, new object[] { 1, past[i] + more }) != names[i + 1 + more]) bad.Add((past[i] + more).ToString());
        Check("a ship's class is the game's own, at both sides of every line between two", bad.Count == 0 && (string)of.Invoke(null, new object[] { 56, 78 }) == "Ultra Large" && (string)of.Invoke(null, new object[] { 1, 1 }) == "Small", List(bad));
        // The game's own lines, out of its own routine: every number it compares the tiles with.
        byte[] il = rate.GetMethodBody().GetILAsByteArray();
        Check("  and the game still draws the lines there", past.All(n => Enumerable.Range(0, il.Length - 4).Any(i => il[i] == 0x20 && BitConverter.ToInt32(il, i + 1) == n)));
    }

    /// <summary>A ship one step past the yard's class and one just within it, through the game's own radio, books, docking and loading, at both berths.</summary>
    private static void Sizes(Ship port, string name, string most, int wide, int high, int within, int withinHigh)
    {
        Console.WriteLine("P. How large a ship " + name + " takes");
        Harmony h = new Harmony("test.sizes");
        h.Patch(typeof(Interaction).GetMethod("ApplyEffects"), new HarmonyMethod(typeof(Quiet).GetMethod("Effects", Any)) { priority = Priority.Last });
        FieldInfo post = AccessTools.Field(typeof(StarSystem), "_messagesEnRoute");
        MethodInfo hear = AccessTools.Method(typeof(Comms), "ReceiveMessage"), holds = torch.GetType("Torchship.OpenBerth", true).GetMethod("Holds", Any);
        Type model = torch.GetType("Torchship.DockModel", true);
        object yard_ = model.GetMethod("Of", Any).Invoke(null, new object[] { Id }), page = FormatterServices_(typeof(MFDComms));
        CondOwner stands = null, primary = null;
        Ship hers = null; ShipMessage heard = null;
        Action<int, int> make = (c, r) =>
        {
            hers = Moorable(out stands, out primary, c, r); mine = hers;
            stars.dictShips["MINE"] = hers; stars.dictShips[Id] = dock;
            dock.objSS.bIsBO = true; WatchTests.Set(player, "_objShip", hers); WatchTests.Set(hers.ShipCO, "_objShip", hers); WatchTests.Set(dock.ShipCO, "_objShip", dock);
            AccessTools.Field(typeof(CrewSim), "aLoadedShips").SetValue(null, new List<Ship> { hers, dock });
            foreach (Ship s in new[] { hers, dock })
            {
                s.objSS.vPosx = port.objSS.vPosx; s.objSS.vPosy = port.objSS.vPosy;
                FieldInfo path = AccessTools.Field(typeof(ShipSitu), "aPathRecent"); path.SetValue(s.objSS, Activator.CreateInstance(path.FieldType));
            }
            Books();
        };
        Func<Ship, Interaction, string> say = (to, ia) =>
        {
            ia.objUs = player; ia.objThem = to.ShipCO;
            ShipMessage m = hers.Comms.SendMessage(ia, "");
            post.SetValue(stars, new Dictionary<string, ShipMessage>());
            hers.Comms.Clearance = null;
            hear.Invoke(to.Comms, new object[] { m });
            heard = to.Comms.GetMessages("MINE").Where(x => x.SenderRegId == to.strRegID).LastOrDefault();
            return heard == null ? "no answer" : heard.Interaction.strName;
        };
        // The two things a pilot says to come in: which berth, and which port of it.
        Func<bool, string> asks = open => { Interaction ia = DataHandler.GetInteraction("SHIPMultiDockSelect"); ia.strTitle = (string)model.GetProperty(open ? "OpenOffer" : "Corridor", Any).GetValue(yard_, null); return say(dock, ia); };
        Func<bool, string> picks = open =>
        {
            Interaction reply = DataHandler.GetInteraction("SHIPMultiDockSelectAllow"); reply.objUs = dock.ShipCO; reply.objThem = hers.ShipCO;
            if (open) reply.strTitle = (string)model.GetProperty("OpenOffer", Any).GetValue(yard_, null);
            Interaction ia = ((List<Interaction>)AccessTools.Method(typeof(MFDComms), "BuildInvIas").Invoke(page, new object[] { reply, dock.ShipCO })).FirstOrDefault(i => i.strName == "SHIPDock");
            return ia == null ? "no port" : say(dock, ia);
        };
        Func<bool> cleared = () => Comms.ContainsClearance(heard.Interaction.LootCTsThem);
        string account = port.strRegID + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        Func<List<LedgerLI>> owed = () => Ledger.GetUnpaidLIs(null, "player", null, true);

        make(wide, high);
        string hersIs = (string)model.GetMethod("ClassOf", Any).Invoke(null, new object[] { wide, high });
        foreach (bool open in new[] { false, true })
        {
            string where = open ? "the open berth" : "the corridor", first = asks(open), words = heard.MessageText;
            if (!open) Console.WriteLine("    " + wide + " by " + high + " tiles, it answers: " + words);
            Check(where + ": a ship of " + wide * high + " tiles is refused when she asks, by her class and the yard's, before a port is offered or a charge named", first == "SHIPTsDockDenyTooLarge" && words.EndsWith("Your ship is " + hersIs + ", too large for our berth. We take ships up to " + most + ".", StringComparison.Ordinal) && !words.Contains("$") && !words.Contains("|") && !words.Contains("["), first + ": " + words);
            Check("  and if she names a port all the same, with no clearance and nothing on any account", picks(open) == "SHIPTsDockDenyTooLarge" && !cleared() && owed().Count == 0, heard.Interaction.strName + " " + owed().Count);
        }
        Interaction there = DataHandler.GetInteraction("SHIPMultiDockSelect");
        Check("the port itself does not mind her size", !say(port, there).Contains("TooLarge"), heard == null ? null : heard.Interaction.strName);

        limits.Value = false;
        foreach (bool open in new[] { false, true })
        {
            string first = asks(open), words = heard.MessageText, second = picks(open);
            Check((open ? "the open berth" : "the corridor") + " with the setting off: told the charge, and cleared", first == "SHIPMultiDockSelectAllow" && words.Contains("The berth charge is") && cleared(), first + " " + second);
        }
        // Off, the walls still count: one of the yard's, stood where a piece of her hull would come to lie.
        CondOwner plate = Aboard[hers].First(c => c.strCODef == "ItmWallTSDO01");
        CondOwner wall = Fitted("ItmWallTSDO01", "yard-wall", stands.tf.position.x + plate.tf.position.x - primary.tf.position.x, stands.tf.position.y - 2f + plate.tf.position.y - primary.tf.position.y, 0f, dock);
        string tight = asks(false);
        Check("  but one that would lie in the yard's own walls does not fit, as before", tight.Contains("DoesNotFit") && !cleared(), tight);
        limits.Value = true;
        Check("  and with it on is told of her size, which she can look up", asks(false) == "SHIPTsDockDenyTooLarge");
        limits.Value = false;
        dock.RemoveCO(wall);

        foreach (bool open in new[] { false, true })
        {
            string where = open ? "in the open berth" : "at the corridor";
            limits.Value = false;
            if (open) make(wide, high);
            hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = open ? "berth-1~open" : "berth-1" };
            CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
            limits.Value = true;
            Func<bool> lies = () => hers.IsDockedWith(dock) && dock.IsDockedWith(hers) && (bool)holds.Invoke(null, new object[] { hers }) == open;
            bool at = lies();
            foreach (bool herFirst in new[] { true, false })
            {
                foreach (Ship x in new[] { hers, dock }) { WatchTests.Set(x, "aDocked", new Dictionary<string, Ship>()); x.ResetDockedCache(); x.objSS._dockGroup = null; }
                (herFirst ? hers : dock).InitDocking(Ship.Loaded.Full);
                at &= lies();
            }
            Check(where + " a ship past the class, as one built out there is, stays with the setting on, and through a save", at);
            string bill = say(dock, DataHandler.GetInteraction("SHIPUnDock"));
            foreach (LedgerLI l in Ledger.GetUnpaidLIs(null, "player", null, true)) l.fTimePaid = 1.0;
            string go = say(dock, DataHandler.GetInteraction("SHIPUnDock"));
            Check("  she hears of her bill as any ship does, and paid up is cleared to leave", bill == "SHIPUndockDenyUnpaidFee" && cleared(), bill + " " + go);
            CrewSim.UndockShip(hers, dock, false);
            Check("  and goes; to come back she would have to fit the class", !hers.IsDocked() && asks(open) == "SHIPTsDockDenyTooLarge");
        }
        make(within, withinHigh);
        foreach (bool open in new[] { false, true })
        {
            string first = asks(open), second = picks(open);
            Check((open ? "the open berth" : "the corridor") + ": a ship of " + within * withinHigh + " tiles, just within the class, is told the charge and cleared", first == "SHIPMultiDockSelectAllow" && cleared(), first + " " + second);
        }
        h.UnpatchSelf();
    }

    private static class Quiet { internal static bool Effects(Interaction __instance) { return !__instance.strName.StartsWith("SHIP", StringComparison.Ordinal) && !__instance.strName.StartsWith("MS", StringComparison.Ordinal); } }

    private static void Radio(Ship hers, string port, string where, string way)
    {
        Console.WriteLine("O. The transponder, at " + Id + "'s " + where + " (the game's own radio, account books and search for things)");
        Harmony h = new Harmony("test.radio");
        h.Patch(typeof(Interaction).GetMethod("ApplyEffects"), new HarmonyMethod(typeof(Quiet).GetMethod("Effects", Any)) { priority = Priority.Last });
        WatchTests.Set(player, "aMyShips", new HashSet<string> { "MINE" });
        player.mapConds.Remove("IsDockingFreePass");
        if (!player.HasCond("TutorialDockingFeesStart")) player.AddCondAmount("TutorialDockingFeesStart", 1.0);
        Func<string, string, bool, CondOwner> device = (kind, id, on) =>
        {
            CondOwner co = Bodied(Thing(kind));
            co.mapGUIPropMaps["Data"] = new Dictionary<string, string> { { "strRegID", id } };
            co.ZeroCondAmount("IsReadyTransponderReset");
            co.tf.position = new Vector3(hers.vShipPos.x + 6, hers.vShipPos.y - 12, 0f);
            if (on) hers.AddCO(co, true);
            return co;
        };
        WatchTests.Set(hers.ShipCO, "_objShip", hers); WatchTests.Set(dock.ShipCO, "_objShip", dock);
        CondOwner own = device("ItmTransponder01OnR", "MINE", true);
        Books();
        string account = port + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
        Func<List<LedgerLI>> bill = () => Ledger.GetUnpaidLIs(account, "player", null, false, "MINE");
        Action pay = () => { StarSystem.fEpoch += 600.0; foreach (LedgerLI l in Ledger.GetUnpaidLIs(null, "player", null, true)) l.fTimePaid = 1.0; };
        FieldInfo post = AccessTools.Field(typeof(StarSystem), "_messagesEnRoute");
        MethodInfo hear = AccessTools.Method(typeof(Comms), "ReceiveMessage");
        Func<List<string>> lines = () => dock.Comms.GetAvailableInteractions(player).Select(i => i.strName).ToList();
        // Picks a line on the page, lets the drydock hear it, and gives its answer.
        ShipMessage heard = null;
        Func<string, string> ask = name =>
        {
            Interaction ia = dock.Comms.GetAvailableInteractions(player).FirstOrDefault(i => i.strName == name);
            if (ia == null) return "not offered";
            ShipMessage m = hers.Comms.SendMessage(ia, "");
            post.SetValue(stars, new Dictionary<string, ShipMessage>());
            hers.Comms.Clearance = null;
            hear.Invoke(dock.Comms, new object[] { m });
            heard = dock.Comms.GetMessages("MINE").Where(x => x.SenderRegId == Id).LastOrDefault();
            if (heard == null) return "no answer";
            return heard.Interaction.strName;
        };
        Func<string, string> spoken = name => ask(name) == null ? null : heard.MessageText;
        Func<bool> cleared = () => { string a = ask("SHIPUnDock"); return Comms.ContainsClearance(heard.Interaction.LootCTsThem); };
        const string Release = "SHIPTsTransponderRelease", New = "SHIPTsTransponderNew";
        Check("before she docks nothing of it is offered", !lines().Any(l => l.Contains("Transponder")), List(lines()));
        hers.Comms.Clearance = new Clearance { TargetRegId = Id, DockID = way };
        CrewSim.DockShip(hers, Id, null, null, hers.Comms.Clearance);
        pay();
        Func<Interaction> removal = () => { Interaction ia = DataHandler.GetInteraction("MSTransponder01OnRUninstall"); ia.objUs = own; ia.objThem = own; ia.ApplyEffects(); return ia; };
        if (!DataHandler.dictInteractions.ContainsKey("MSTransponder01OnRUninstall"))
        {
            // As Installables.Create makes it from the game's own job.
            JsonInstallable job = DataHandler.dictInstallables["Transponder01OnRUninstall"];
            DataHandler.dictInteractions["MSTransponder01OnRUninstall"] = new JsonInteraction { strName = "MSTransponder01OnRUninstall", strDesc = "[us] is done.", strThemType = "Other", objLootModeSwitch = job.strLootOut };
        }
        Check("a ship that asks for nothing is as the game has her: the job still breaks it four times in five", removal().objLootModeSwitch.strName == "ItmTransponder01LooseChance");
        Check("  and with another ship's fitted, or none, she is cleared as ever", ((Func<bool>)(() => { hers.RemoveCO(own); bool none = cleared(); CondOwner x = device("ItmTransponder01OnR", "OTHER", true); bool with = cleared(); hers.RemoveCO(x); hers.AddCO(own, true); return none && with; }))());
        Check("berthed, she is offered the release, and no replacement while hers is in place", lines().Contains(Release) && !lines().Contains(New), List(lines()));
        WatchTests.Set(player, "aMyShips", new HashSet<string>());
        Check("somebody else's ship is offered nothing", !lines().Any(l => l.Contains("Transponder")));
        WatchTests.Set(player, "aMyShips", new HashSet<string> { "MINE" });

        string words = spoken(Release);
        Console.WriteLine("    asked, it answers: " + words);
        Check("asked, harbour control releases it, notes her ID and tells the fine", heard.Interaction.strName == "SHIPTsTransponderReleased" && words.Contains("MINE") && words.Contains("$15,000") && hers.ShipCO.HasCond("IsTsTransponderReleased") && bill().Count == 0, heard.Interaction.strName);
        Check("the release is not offered twice", !lines().Contains(Release) && !lines().Contains(New));
        Check("it now comes out whole", removal().objLootModeSwitch.GetLootNames().SequenceEqual(new[] { "ItmTransponder01Loose" }));
        Check("with it still in place she may leave", cleared());

        hers.RemoveCO(own);
        CondOwner loose = device("ItmTransponder01Loose", "MINE", false); loose.tf.position = new Vector3(dock.vShipPos.x + 40, dock.vShipPos.y - 60, 0f); dock.AddCO(loose, false);
        words = spoken("SHIPUnDock");
        Console.WriteLine("    with it out: " + words);
        Check("with it out she is refused, and told what to do", heard.Interaction.strName == "SHIPTsUndockDenyNoTransponder" && !Comms.ContainsClearance(heard.Interaction.LootCTsThem) && bill().Count == 0);
        words = spoken(New);
        Console.WriteLine("    asked for another: " + words);
        Check("while hers is lying about in the yard no second one is sold", heard.Interaction.strName == "SHIPTsTransponderAnswers" && bill().Count == 0);

        CondOwner shop = Thing("ItmCrate01"); shop.mapConds["IsTraderNPC"] = DataHandler.GetCond("IsTraderNPC"); shop.mapConds["IsTraderNPC"].fCount = 1.0;
        loose.objCOParent = shop;
        Check("one sold to a counter is gone, and a new one can be had", ask(New) == "SHIPTsTransponderSold" && bill().Count == 1 && bill()[0].fAmount == 29000f);
        loose.objCOParent = null; pay();
        CondOwner extra = Aboard[dock].LastOrDefault(c => c.strCODef == "ItmTransponder01Loose" && c != loose); if (extra != null) dock.RemoveCO(extra);

        // Another ship's.
        CondOwner other = device("ItmTransponder01OnR", "OTHER", true);
        words = spoken("SHIPUnDock");
        Console.WriteLine("    with another ship's fitted: " + words);
        Check("with another ship's fitted she is refused and fined $15,000, owed to the port", heard.Interaction.strName == "SHIPTsUndockDenyTransponder" && bill().Count == 1 && bill()[0].fAmount == 15000f);
        ask("SHIPUnDock"); ask("SHIPUnDock");
        Check("asked again, she is refused again and not fined again", heard.Interaction.strName == "SHIPTsUndockDenyTransponder" && bill().Count == 1);
        pay();
        Check("paid, but the wrong one still in place, she stays, at no new fine", ask("SHIPUnDock") == "SHIPTsUndockDenyTransponder" && bill().Count == 0);
        hers.RemoveCO(other); hers.AddCO(own, true); dock.RemoveCO(loose);
        Check("paid and with her own back she is cleared", cleared());
        hers.RemoveCO(own); hers.AddCO(other, true);
        Check("a second switch after that is a second offence", ask("SHIPUnDock") == "SHIPTsUndockDenyTransponder" && bill().Count == 1);
        hers.RemoveCO(other); hers.AddCO(own, true);
        Check("with her own back and the fine unpaid the bill holds her", ask("SHIPUnDock") == "SHIPUndockDenyUnpaidFee", heard.Interaction.strName);
        player.AddCondAmount("IsDockingFreePass", 1.0);
        Check("  a pilot who docks free too", ask("SHIPUnDock") == "SHIPUndockDenyUnpaidFee", heard.Interaction.strName);
        player.ZeroCondAmount("IsDockingFreePass");
        pay();
        Check("  until it is paid", cleared());

        // A clearance, and then the transponder out.
        object clamps = FormatterServices_(typeof(GUIDockSys));
        MethodInfo clamp = torch.GetType("Torchship.Transponders", true).GetNestedType("StillInOrder", Any).GetMethod("Prefix", Any);
        self = hers.ShipCO; hers.Comms.Clearance = new Clearance { TargetRegId = Id };
        clamp.Invoke(null, new[] { clamps });
        bool kept = hers.Comms.Clearance != null;
        hers.RemoveCO(own);
        clamp.Invoke(null, new[] { clamps });
        Check("a clearance holds while hers is in place, and is no good once it is out", kept && hers.Comms.Clearance == null);

        // Lost, or broken.
        CondOwner broken = device("ItmTransponder01Dmg", "MINE", true);
        Check("broken in place counts as none", ask("SHIPUnDock") == "SHIPTsUndockDenyNoTransponder");
        Check("the replacement costs the game's own list price", own.GetCondAmount("StatBasePrice") == 29000.0);
        int before = Aboard[dock].Count;
        words = spoken(New);
        Console.WriteLine("    asked for one when hers is broken: " + words);
        CondOwner sold = Aboard[dock].LastOrDefault(c => c.strCODef == "ItmTransponder01Loose");
        Check("lost or broken, a new one with her ID lies in Deliveries, $29,000 on the bill", heard.Interaction.strName == "SHIPTsTransponderSold" && sold != null && Aboard[dock].Count == before + 1 && sold.GetGPMInfo("Data", "strRegID") == "MINE" && !sold.HasCond("IsReadyTransponderReset") && bill().Count == 1 && bill()[0].fAmount == 29000f
            && dock.mapZones["Deliveries"].aTiles.Contains(dock.GetTileIndexAtWorldCoords(sold.tf.position.x, sold.tf.position.y)), heard.Interaction.strName);
        Check("and no more after it", ask(New) == "SHIPTsTransponderAnswers" && bill().Count == 1);
        hers.RemoveCO(broken); hers.AddCO(own, true); pay();
        Check("fitted and paid, she is cleared", cleared());

        // Saved: the marks are on the ship's own record, which the game saves whole.
        Check("the release is kept on the ship's own record, by a condition the game knows", hers.ShipCO.HasCond("IsTsTransponderReleased") && DataHandler.dictConds.ContainsKey("IsTsTransponderReleased") && DataHandler.dictConds.ContainsKey("IsTsTransponderFined"));
        CrewSim.UndockShip(hers, dock, false);
        Check("away, the lock is on again: the job breaks it as it did, and no yard asks", !hers.ShipCO.HasCond("IsTsTransponderReleased") && !hers.ShipCO.HasCond("IsTsTransponderFined") && removal().objLootModeSwitch.strName == "ItmTransponder01LooseChance");
        if (sold != null) dock.RemoveCO(sold);
        h.UnpatchSelf();
    }
}
