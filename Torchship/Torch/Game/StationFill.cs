using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The refuel kiosk's O2, N2 and RCS rows, by designation and in the author's fill order (21 Dec): tanks attached
    /// to the ship's pumps and thrusters first, sharing the purchase in proportion to the room each has; then tanks
    /// marked for station fill. Extends the game's own rows rather than replacing them: the vessels the game fills are
    /// all still filled, by the same rows, and the bill is the game's.
    ///
    /// Which row fills a vessel: an O2 vessel is filled by the O2 row wherever it stands; an N2 vessel on an air pump's
    /// input by the N2 row (as the game does); anything else the game's RCS row fills (a vessel on an RCS intake) by the
    /// RCS row, unless it is designated for CO2, which no row sells. A marked N2 vessel that is attached to nothing is
    /// filled by the RCS row, after the intakes' own.
    ///
    /// Ammonia has a row of ours (OurRow), for the stock any-gas canister: those an evaporator feeds from first,
    /// holding ammonia or nothing, then any other already holding ammonia. Peroxide has another, for our own tanks of it.
    /// </summary>
    internal static class StationFill
    {
        internal const double R = 0.008314000442624092;                 // the kiosk's own constant, kPa m3 / (mol K)
        internal const double MO2 = 0.03199880197644234, MN2 = 0.028013398870825768;     // kg/mol, the kiosk's own

        internal sealed class Tank
        {
            internal CondOwner Co;
            internal double Cap, Aboard;    // kg at its rating and present temperature; kg in it now
            internal int Tier;              // 0 attached, 1 marked
            internal double Room { get { return Math.Max(0.0, Cap - Aboard); } }
        }

        internal sealed class Plan
        {
            internal readonly List<Tank> O2 = new List<Tank>(), N2 = new List<Tank>(), Rcs = new List<Tank>(), NH3 = new List<Tank>(), H2O2 = new List<Tank>(), D2 = new List<Tank>();
        }

        /// <summary>On when the tanks were made; if the game's data would not take them (1.1.0.4), the stock fill runs.</summary>
        internal static bool On { get { return Equipment.Made > 0; } }

        private static CondTrigger Ct(string name)
        {
            CondTrigger ct;
            return DataHandler.dictCTs != null && DataHandler.dictCTs.TryGetValue(name, out ct) ? ct : null;
        }

        /// <summary>The vessels each row fills, in tiers. Each vessel is in one row at most.</summary>
        internal static Plan Make(Ship ship)
        {
            Plan plan = new Plan();
            if (ship == null) return plan;
            HashSet<CondOwner> seen = new HashSet<CondOwner>();

            // O2: every installed stock O2 canister aboard, attached or not, as the game fills them.
            CondTrigger stockO2 = Ct("TIsRTAO2Installed");
            if (stockO2 != null)
                foreach (CondOwner co in ship.GetICOs1(stockO2, true, false, true)) Add(plan.O2, seen, co, 0, MO2);

            // On an air pump's input: O2 vessels to the O2 row, installed N2 vessels to the N2 row (the game's).
            CondTrigger pumps = Ct("TIsAirPump02Installed"), canLike = Ct("TIsAirtightShipCan");
            if (pumps != null && canLike != null)
                foreach (CondOwner pump in ship.GetICOs1(pumps, false, false, false))
                    foreach (CondOwner co in Attached(pump, canLike))
                    {
                        if (!co.HasCond("IsInstalled")) continue;
                        if (co.HasCond("IsVesselO2")) Add(plan.O2, seen, co, 0, MO2);
                        else if (co.HasCond("IsVesselN2")) Add(plan.N2, seen, co, 0, MN2);
                    }

            // On an RCS intake (the game's own list): O2 vessels to the O2 row, CO2 vessels nowhere, the rest to RCS.
            foreach (CondOwner co in ship.GetRCSCans())
            {
                if (co == null) continue;
                if (co.HasCond("IsVesselO2")) Add(plan.O2, seen, co, 0, MO2);
                else if (!co.HasCond("IsVesselCO2")) Add(plan.Rcs, seen, co, 0, MN2);
            }

            // Marked and attached to nothing above: after the attached ones, by designation.
            CondTrigger marked = Ct(Equipment.MarkedTest);
            if (marked != null)
                foreach (CondOwner co in ship.GetICOs1(marked, true, false, true))
                {
                    if (co == null || co.HasCond("IsDamaged")) continue;
                    if (co.HasCond("IsVesselO2")) Add(plan.O2, seen, co, 1, MO2);
                    else if (co.HasCond("IsVesselN2")) Add(plan.Rcs, seen, co, 1, MN2);
                }
            if (OurRow.Ammonia.On) Ammonia(ship, plan.NH3, seen);
            if (OurRow.Peroxide.On) Peroxide.Fillable(ship, plan.H2O2);
            if (OurRow.Deuterium.On) Deuterium.Fillable(ship, plan.D2);
            return plan;
        }

        private static readonly CondTrigger evaporators = new CondTrigger { strName = "TIsTsEvaporatorFitted", aReqs = new[] { CoolantParts.EvaporatorMark, "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true },
            canisters = new CondTrigger { strName = "TIsTsCanisterFitted", aReqs = new[] { "IsVessel01", "IsInstalled" }, aForbids = new[] { "IsDamaged" }, bAND = true };

        private static void Ammonia(Ship ship, List<Tank> row, HashSet<CondOwner> seen)
        {
            HashSet<CondOwner> feeds = new HashSet<CondOwner>();
            foreach (CondOwner evaporator in ship.GetICOs1(evaporators, false, false, true))
            {
                CondOwner c = Fittings.VesselAt(ship, evaporator.GetPos(CoolantParts.Feed));
                if (c != null) feeds.Add(c);
            }
            foreach (CondOwner co in ship.GetICOs1(canisters, false, false, true))
            {
                if (co == null || co.GasContainer == null) continue;
                FittingModel.Vessel v = Fittings.Model(co);
                int turn = CoolantModel.AmmoniaTurn(v.Total, v.Of("NH3"), feeds.Contains(co));
                if (turn >= 0) Add(row, seen, co, turn, CoolantModel.AmmoniaMolar);
            }
        }

        /// <summary>
        /// What a consumer draws from: the vessels on its gas input points, as the game finds them, and through a
        /// fitting on an input the bottles the consumer draws from behind it (Fittings.Answer): those count as attached.
        /// </summary>
        internal static List<CondOwner> Attached(CondOwner consumer, CondTrigger ct)
        {
            List<CondOwner> found = new List<CondOwner>();
            if (consumer == null || consumer.mapPoints == null || consumer.ship == null) return found;
            Fittings.Push(Fittings.Drawing);        // so a fitting on the input answers for the bottles behind it
            try
            {
                foreach (KeyValuePair<string, Vector2> point in consumer.mapPoints)
                {
                    if (point.Key == null || point.Key.IndexOf("GasInput", StringComparison.Ordinal) < 0) continue;
                    List<CondOwner> here = new List<CondOwner>();
                    consumer.ship.GetCOsAtWorldCoords1(consumer.GetPos(point.Key), ct, true, false, here);
                    foreach (CondOwner co in here) if (co != null && !found.Contains(co)) found.Add(co);
                }
            }
            finally { Fittings.Pop(); }
            return found;
        }

        private static void Add(List<Tank> row, HashSet<CondOwner> seen, CondOwner co, int tier, double molar)
        {
            if (co == null || seen.Contains(co) || co.GasContainer == null) return;
            double v = co.GetCondAmount("StatVolume"), pmax = co.GetCondAmount("StatGasPressureMax"), t = co.GetCondAmount("StatGasTemp");
            if (!(v > 0.0) || !(pmax > 0.0) || !(t > 0.0)) return;
            // Counted at the temperature it is at; one with a cooling sleeve, at the temperature the fill leaves it at:
            // its set point while the sleeve runs, the station chilling it free; the room's if the sleeve is off, as Ad
            // Aspera then warms it and lets the rest out. A tank given no gas is left as it is.
            double cap, aboard;
            SleeveModel.Quote(v, pmax, co.GetCondAmount("StatGasPressure"), t, SleeveHeat.FillTemperature(co, t), molar, out cap, out aboard);
            seen.Add(co);
            row.Add(new Tank { Co = co, Cap = cap, Aboard = aboard, Tier = tier });
        }

        internal static void Totals(List<Tank> row, out double aboard, out double cap)
        {
            FillPlan.Row(row.ConvertAll(t => t.Aboard), row.ConvertAll(t => t.Cap), out aboard, out cap);
        }

        /// <summary>Shares a row's purchase out by the fill order and puts it in, saying each time how many kilograms went in.</summary>
        internal static void Deliver(List<Tank> row, double kg, Action<CondOwner, double> put, Action<double> went)
        {
            List<double> room = new List<double>();
            List<int> tier = new List<int>();
            foreach (Tank t in row) { room.Add(t.Room); tier.Add(t.Tier); }
            double[] give = FillPlan.Share(kg, room, tier);
            for (int i = 0; i < row.Count; i++)
            {
                if (!(give[i] > 0.0)) continue;
                put(row[i].Co, give[i]);
                went(give[i]);
            }
        }

        internal static Action<CondOwner, double> Gas(string gas, double molar) { return (co, kg) => co.GasContainer.AddGasMols(gas, kg / molar); }

        internal static GUIStationRow Row(GUIStationRefuel kiosk, string name)
        {
            return Traverse.Create(kiosk).Field(name).GetValue<GUIStationRow>();
        }
    }

    /// <summary>The kiosk's O2, N2 and RCS rows show the vessels station fill will fill.</summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
    internal static class StationFillRows
    {
        private static void Postfix(GUIStationRefuel __instance, Ship ___ship)
        {
            try
            {
                if (!StationFill.On || ___ship == null) return;
                StationFill.Plan plan = StationFill.Make(___ship);
                Show(StationFill.Row(__instance, "rowLifeO2"), plan.O2);
                Show(StationFill.Row(__instance, "rowLifeN2"), plan.N2);
                Show(StationFill.Row(__instance, "rowFuelRCS"), plan.Rcs);
                OurRow.Ammonia.Show(__instance, plan.NH3);
                OurRow.Peroxide.Show(__instance, plan.H2O2);
                OurRow.Deuterium.Show(__instance, plan.D2);
                GUIStationRow d2 = OurRow.Deuterium.Of(__instance);
                if (d2 != null) d2.gameObject.SetActive(plan.D2.Count > 0);        // only a ship with a tank for it is offered any
            }
            catch (Exception e) { Report.Once("Station fill rows failed", e); }
        }

        private static void Show(GUIStationRow row, List<StationFill.Tank> tanks)
        {
            // A row the game shows with nothing for sale (the empty universe's ending) is left as it is.
            if (row == null || row.nType != 0 || !(row.fInv > 0f)) return;
            double aboard, cap;
            StationFill.Totals(tanks, out aboard, out cap);
            // No listener added: the game's own, added when it laid the row out, still updates the totals.
            row.Init(row.strService, row.fPrice, row.fInv, 0f, (float)aboard, (float)cap, 0f, null);
        }
    }

    /// <summary>
    /// On Accept, before the game's own fill: the O2, N2 and RCS rows' gas goes in by the fill order, and those rows'
    /// purchased amounts are set to nothing so the game's loops add no more. Their totals are untouched, so the game
    /// bills them as ever. After Torchship's fuel buy-back, and after Ad Aspera's own step, whose settling of the
    /// filled vessels' temperature then covers ours.
    /// </summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
    [HarmonyAfter("com.badmojo.ostranauts.adaspera")]
    internal static class StationFillSubmit
    {
        private static void Prefix(GUIStationRefuel __instance, Ship ___ship)
        {
            try
            {
                if (!StationFill.On || ___ship == null) return;
                GUIStationRow o2 = StationFill.Row(__instance, "rowLifeO2"), n2 = StationFill.Row(__instance, "rowLifeN2"), rcs = StationFill.Row(__instance, "rowFuelRCS");
                GUIStationRow nh3 = OurRow.Ammonia.Of(__instance), h2o2 = OurRow.Peroxide.Of(__instance), d2 = OurRow.Deuterium.Of(__instance);
                bool any = Buys(o2) | Buys(n2) | Buys(rcs) | Buys(nh3) | Buys(h2o2) | Buys(d2);        // each is looked at, not only up to the first
                if (!any) return;
                // If the bill cannot be paid the game refuses the whole order; then nothing is filled here either.
                CondOwner self = __instance.COSelf;
                Interaction ia = self == null ? null : self.GetInteractionCurrent();
                CondOwner buyer = ia == null ? null : ia.objThem;
                if (buyer == null || self.ship == null) return;
                string port = self.ship.strRegID + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
                float total = Traverse.Create(__instance).Method("GetTotal", port, buyer.strID, ___ship.strRegID).GetValue<float>();
                if ((double)total > buyer.GetCondAmount("StatUSD")) return;

                StationFill.Plan plan = StationFill.Make(___ship);
                bool rcsBought = rcs != null && rcs.fPurchased > 0f;
                Fill(o2, plan.O2, StationFill.Gas("O2", StationFill.MO2));
                Fill(n2, plan.N2, StationFill.Gas("N2", StationFill.MN2));
                Fill(rcs, plan.Rcs, StationFill.Gas("N2", StationFill.MN2));
                // The game's tutorial step for a first refuel looks at the RCS row's purchase after its fill, which is now nothing.
                if (rcsBought && buyer.HasCond("TutorialRefuelStart")) buyer.AddCondAmount("TutorialRefuelComplete", 1.0);
                Sell(nh3, plan.NH3, StationFill.Gas("NH3", CoolantModel.AmmoniaMolar), OurRow.Ammonia.Label, port, buyer.strID, ___ship.strRegID);
                Sell(h2o2, plan.H2O2, Peroxide.Fill, OurRow.Peroxide.Label, port, buyer.strID, ___ship.strRegID);
                Sell(d2, plan.D2, Deuterium.Fill, OurRow.Deuterium.Label, port, buyer.strID, ___ship.strRegID);
            }
            catch (Exception e) { Report.Once("Station fill failed; the game's own fill ran instead", e); }
        }

        /// <summary>Whether anything is bought on this row. A slider's rounding is not: it is cleared, so the game neither bills it nor fills with it.</summary>
        private static bool Buys(GUIStationRow row)
        {
            if (row == null) return false;
            if (FillPlan.Buys(row.fPurchased, row.fMax)) return true;
            if (row.nType == 0) { row.fPurchased = 0f; row.fTotal = 0f; }
            return false;
        }

        /// <summary>
        /// Fills and bills a row of ours. The game bills only its own rows: ours goes on the bill as its own entry, which the game
        /// then pays with the rest. The game never fills this row, so only what went in is billed if the fill should stop halfway.
        /// </summary>
        private static void Sell(GUIStationRow row, List<StationFill.Tank> tanks, Action<CondOwner, double> put, string label, string port, string buyer, string ship)
        {
            if (row == null || !(row.fPurchased > 0f)) return;
            float bought = row.fPurchased, due = row.fTotal;
            row.fTotal = 0f;
            try { Fill(row, tanks, put); }
            finally { Ledger.AddLI(new LedgerLI(port, buyer, due * (bought - row.fPurchased) / bought, label, ship)); }
        }

        private static void Fill(GUIStationRow row, List<StationFill.Tank> tanks, Action<CondOwner, double> put)
        {
            if (row == null || !(row.fPurchased > 0f)) return;
            // Counted down as it goes in: should this stop halfway, the game's own fill has just the rest to do.
            StationFill.Deliver(tanks, row.fPurchased, put, kg => row.fPurchased = Math.Max(0f, row.fPurchased - (float)kg));
            row.fPurchased = 0f;
        }
    }

    /// <summary>
    /// A kiosk row of ours, under nitrogen: ammonia, then peroxide, then liquid deuterium. The game has no such rows, so each is one more of its own
    /// kind, counted in its life support subtotal, its total and what it checks the buyer's money against; StationFillSubmit
    /// bills and fills them.
    /// </summary>
    internal sealed class OurRow
    {
        internal static readonly OurRow Ammonia = new OurRow("Ammonia (kg)", "rowTsAmmonia", () => CoolantParts.Made > 0);
        internal static readonly OurRow Peroxide = new OurRow("Peroxide (kg)", "rowTsPeroxide", () => PeroxideParts.Made > 0);
        internal static readonly OurRow Deuterium = new OurRow("Deuterium (kg)", "rowTsDeuterium", () => Torchship.Deuterium.Made > 0);
        private static readonly OurRow[] All = { Ammonia, Peroxide, Deuterium };
        private static readonly string[] Subtotals = { "rowFuelTotal", "rowLifeTotal", "rowPowerTotal", "rowDockTotal", "rowFinesTotal" };

        internal readonly string Label, Name;
        internal float Price;                   // set with the regional prices, each time the kiosk lays out its rows
        private readonly Func<bool> made;
        private readonly ConditionalWeakTable<GUIStationRefuel, GUIStationRow> rows = new ConditionalWeakTable<GUIStationRefuel, GUIStationRow>();

        private OurRow(string label, string name, Func<bool> made) { Label = label; Name = name; this.made = made; }

        /// <summary>On when the parts it fills were made.</summary>
        internal bool On { get { return StationFill.On && made(); } }

        internal GUIStationRow Of(GUIStationRefuel kiosk)
        {
            GUIStationRow row;
            return kiosk != null && rows.TryGetValue(kiosk, out row) && row != null ? row : null;
        }

        internal void Show(GUIStationRefuel kiosk, List<StationFill.Tank> tanks)
        {
            GUIStationRow row = Of(kiosk), n2 = StationFill.Row(kiosk, "rowLifeN2");
            if (row == null || n2 == null) return;
            double aboard, cap;
            StationFill.Totals(tanks, out aboard, out cap);
            Traverse update = Traverse.Create(kiosk).Method("UpdateFields");
            // The station has as much as it has nitrogen: none in the empty universe's ending, where the game sells nothing.
            row.Init(Label, Price, n2.fInv, 0f, (float)aboard, n2.fInv > 0f ? (float)cap : 0f, 0f, () => update.GetValue());
            update.GetValue();
        }

        [HarmonyPatch(typeof(GUIStationRefuel), "Awake")]
        internal static class Built
        {
            private static void Postfix(GUIStationRefuel __instance, Transform ___tfList)
            {
                try
                {
                    GUIStationRow after = StationFill.Row(__instance, "rowLifeN2");
                    GameObject original = Resources.Load("GUIShip/GUIStationRow") as GameObject;
                    if (after == null || original == null || ___tfList == null) return;
                    int below = 1;
                    foreach (OurRow ours in All)
                    {
                        if (!ours.On || ours.Of(__instance) != null) continue;
                        GameObject made = UnityEngine.Object.Instantiate(original, ___tfList);
                        made.name = ours.Name;
                        made.transform.SetSiblingIndex(after.transform.GetSiblingIndex() + below++);
                        GUIStationRow row = made.GetComponent<GUIStationRow>();
                        if (row != null) ours.rows.Add(__instance, row);
                    }
                }
                catch (Exception e) { Report.Once("The kiosk's ammonia and peroxide rows could not be added", e); }
            }
        }

        /// <summary>Cleared before the kiosk lays out its rows: it takes what is owed beyond its own rows for a fine.</summary>
        [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
        internal static class Clear
        {
            private static void Prefix(GUIStationRefuel __instance)
            {
                foreach (OurRow ours in All)
                {
                    GUIStationRow row = ours.Of(__instance);
                    if (row != null) { row.fTotal = 0f; row.fPurchased = 0f; }
                }
            }
        }

        private static float Sum(GUIStationRefuel kiosk)
        {
            float sum = 0f;
            foreach (OurRow ours in All) { GUIStationRow row = ours.Of(kiosk); if (row != null) sum += row.fTotal; }
            return sum;
        }

        [HarmonyPatch(typeof(GUIStationRefuel), "UpdateFields")]
        internal static class Totals
        {
            private static void Postfix(GUIStationRefuel __instance)
            {
                try
                {
                    GUIStationRow life = StationFill.Row(__instance, "rowLifeTotal");
                    float ours = Sum(__instance);
                    if (life == null || ours == 0f) return;
                    life.Init(1, life.strService, life.fTotal + ours);
                    float sum = 0f;                 // from the subtotals, so that other mods' rows in them count too
                    foreach (string name in Subtotals) { GUIStationRow r = StationFill.Row(__instance, name); if (r != null) sum += r.fTotal; }
                    Traverse.Create(__instance).Field("txtTotal").Property("text").SetValue(sum.ToString("#.00"));
                }
                catch (Exception e) { Report.Once("Totalling the kiosk's ammonia and peroxide rows failed", e); }
            }
        }

        [HarmonyPatch(typeof(GUIStationRefuel), "GetTotal")]
        internal static class Owed
        {
            private static void Postfix(GUIStationRefuel __instance, ref float __result) { __result += Sum(__instance); }
        }
    }

    /// <summary>
    /// Regional prices: each time the kiosk lays out its rows, its gas prices are the game's own times the factor for the
    /// region it stands in (its own station's if that is a region; else the game's nearest traffic control; else the
    /// game's lists of stations in each region). O2, N2 (the RCS row is nitrogen), ammonia and peroxide have placeholder tables; helium-3 and heavy water are
    /// one price everywhere unless set.
    /// </summary>
    [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
    internal static class RegionalPrices
    {
        private static string readO2, readN2, readNH3, readH2O2, readHe3, readD2O;
        private static Dictionary<string, double> o2, n2, nh3, h2o2, he3, d2o;
        private static Dictionary<string, string> regionOf;

        private static void Prefix(GUIStationRefuel __instance)
        {
            try
            {
                Dictionary<string, float> prices = GUIStationRefuel.dictPrices;
                if (prices == null) return;
                Tables();
                string region = Region(__instance);
                Set(prices, "rowLifeO2", "O2", RegionPrice.Factor(o2, region));
                Set(prices, "rowLifeN2", "N2", RegionPrice.Factor(n2, region));
                Set(prices, "rowLifeRCS", "N2", RegionPrice.Factor(n2, region));
                OurRow.Ammonia.Price = (float)(GasContainer.GetGasPrice("NH3") * RegionPrice.Factor(nh3, region));
                OurRow.Peroxide.Price = (float)(Plugin.PricePeroxide.Value * RegionPrice.Factor(h2o2, region));
                OurRow.Deuterium.Price = (float)(Plugin.PriceDeuterium.Value * RegionPrice.Factor(d2o, region));      // heavy water's factors
                Set(prices, "rowFuelHe3", "He3", RegionPrice.Factor(he3, region));
                Set(prices, "rowFuelH2", "H2", RegionPrice.Factor(d2o, region));
            }
            catch (Exception e) { Report.Once("Regional prices failed", e); }
        }

        private static void Set(Dictionary<string, float> prices, string row, string gas, double factor)
        {
            prices[row] = (float)(GasContainer.GetGasPrice(gas) * factor);
        }

        private static void Tables()
        {
            o2 = Read(Plugin.PricesO2.Value, ref readO2, o2, "PricesO2");
            n2 = Read(Plugin.PricesN2.Value, ref readN2, n2, "PricesN2");
            nh3 = Read(Plugin.PricesNH3.Value, ref readNH3, nh3, "PricesNH3");
            h2o2 = Read(Plugin.PricesPeroxide.Value, ref readH2O2, h2o2, "PricesPeroxide");
            he3 = Read(Plugin.PricesHe3.Value, ref readHe3, he3, "PricesHe3");
            d2o = Read(Plugin.PricesHeavyWater.Value, ref readD2O, d2o, "PricesHeavyWater");
        }

        private static Dictionary<string, double> Read(string text, ref string read, Dictionary<string, double> had, string setting)
        {
            if (had != null && text == read) return had;
            read = text;
            List<string> problems = new List<string>();
            Dictionary<string, double> table = RegionPrice.Parse(text, problems);
            foreach (string p in problems) Plugin.Log.LogWarning("[Equipment] " + setting + ": " + p + ".");
            return table;
        }

        /// <summary>
        /// The region the kiosk's station is in: the station's own code if the game counts it as a region, else the
        /// game's own nearest region (the traffic control it last named, AIShipManager.strATCLast), else the game's
        /// station lists.
        /// </summary>
        internal static string Region(GUIStationRefuel kiosk)
        {
            CondOwner self = kiosk == null ? null : kiosk.COSelf;
            Ship ship = self == null ? null : self.ship;
            if (ship != null && ship.objSS != null && ship.objSS.bIsRegion && !string.IsNullOrEmpty(ship.strRegID)) return ship.strRegID;
            if (!string.IsNullOrEmpty(AIShipManager.strATCLast)) return AIShipManager.strATCLast;
            return RegionOfStation(ship != null ? ship.strRegID : null);
        }

        /// <summary>
        /// The region a station is in, from the game's lists of stations: where ships start in each region
        /// (TXT&lt;region&gt;SpawnStations) first, then each region's main stations (TXT&lt;region&gt;MainStations). A list's
        /// own code is a region unless an earlier list already placed it (BCRS is in BCER's list). Null if in none.
        /// </summary>
        internal static string RegionOfStation(string station)
        {
            if (regionOf == null && DataHandler.dictLoot != null)
            {
                regionOf = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string end in new[] { "SpawnStations", "MainStations" })
                {
                    List<KeyValuePair<string, Loot>> lists = new List<KeyValuePair<string, Loot>>();
                    foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                    {
                        if (l.Key == null || l.Value == null || !l.Key.StartsWith("TXT", StringComparison.Ordinal) || !l.Key.EndsWith(end, StringComparison.Ordinal)) continue;
                        string code = l.Key.Substring(3, l.Key.Length - 3 - end.Length);
                        if (code.Length == 0) continue;
                        if (!regionOf.ContainsKey(code)) regionOf[code] = code;
                        lists.Add(new KeyValuePair<string, Loot>(regionOf[code], l.Value));
                    }
                    foreach (KeyValuePair<string, Loot> l in lists)
                        // Read off the list itself rather than rolled for: every line is a sure thing, but rolling needs the game running.
                        foreach (string line in l.Value.aCOs ?? new string[0])
                            foreach (string pick in (line ?? "").Split('|'))
                            {
                                string st = TankModel.Head(pick);
                                if (!string.IsNullOrEmpty(st) && !regionOf.ContainsKey(st)) regionOf[st] = l.Key;
                            }
                }
            }
            string found;
            return station != null && regionOf != null && regionOf.TryGetValue(station, out found) ? found : null;
        }
    }
}
