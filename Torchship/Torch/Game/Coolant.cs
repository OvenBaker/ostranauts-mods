using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdAspera;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Stage B's coolers and radiators at work: which radiator, evaporator and pump each wall cooler has, worked out from
    /// the walls (the rules are CoolantModel's), and handed to Ad Aspera, whose cooler does the rest. Nothing here runs by
    /// itself: Ad Aspera asks once a second for a cooler that runs, the info panel for a part that is looked at, and the
    /// links are only worked out again when something on the ship has been fitted, taken off, broken or switched.
    /// </summary>
    internal static class Coolant
    {
        private const string Memory = "TsLink";         // a settings map of the cooler's own: the game saves it with the item, and carries it through switches and refits
        private const string MemoryRadiator = "radiator", MemoryEvaporator = "evaporator";

        /// <summary>One fitted part.</summary>
        private sealed class Fit
        {
            internal CondOwner Co;
            internal CoolantParts.Kind Kind;
            internal CoolantModel.Part Part;
            internal Radiators.Place Place;                                     // a radiator's outer row
            internal CoolantModel.Link Radiator, Evaporator;                    // a cooler's links
            internal CoolantModel.Link Serves;                                  // a radiator's or evaporator's link
            internal bool Alive { get { return Co != null && !Co.bDestroyed && Co.ship != null; } }
        }

        private sealed class Plan
        {
            internal int Layout, PartsAt;
            internal Vector2 At;
            internal List<CondOwner> Cos;                                       // every coolant part aboard
            internal readonly Dictionary<string, Fit> Fits = new Dictionary<string, Fit>(StringComparer.Ordinal);
            internal readonly List<Radiators.Place> Places = new List<Radiators.Place>();
        }

        private static readonly ConditionalWeakTable<Ship, Plan> Plans = new ConditionalWeakTable<Ship, Plan>();
        private static readonly Radiators.Place[] None = new Radiators.Place[0];
        private static CondTrigger parts;

        /// <summary>Tells Ad Aspera where our coolers' heat goes. Once, at load.</summary>
        internal static void Install()
        {
            Radiators.Watched.Add(CoolantParts.AnyPart);
            Radiators.Watched.Add(SleeveParts.AnySleeve);           // for Sleeves, which keeps its list by the same number
            Radiators.Detached = Detached;
            Radiators.Others = Others;
            Radiators.Rows = Rows;
        }

        // ---------------------------------------------------------------- the links

        /// <summary>The ship's parts and links, worked out again only if the ship has changed. Null while it is still loading.</summary>
        private static Plan Of(Ship ship)
        {
            if (ship == null || CoolantParts.Made == 0 || ship.LoadState < Ship.Loaded.Full) return null;
            int layout = Radiators.Layout(ship);
            Plan plan;
            if (Plans.TryGetValue(ship, out plan) && plan.Layout == layout && plan.At == ship.vShipPos) return plan;
            // A wall put up changes the links, not the parts: only a change among those is worth a search of the whole ship.
            int partsAt = Radiators.Parts(ship);
            plan = Build(ship, plan != null && plan.PartsAt == partsAt ? plan.Cos : Search(ship));
            plan.Layout = layout;
            plan.PartsAt = partsAt;
            plan.At = ship.vShipPos;
            Plans.Remove(ship);
            Plans.Add(ship, plan);
            return plan;
        }

        private static List<CondOwner> Search(Ship ship)
        {
            if (parts == null) parts = new CondTrigger { strName = "TIsTsCoolantPart", aReqs = new[] { CoolantParts.AnyPart, "IsInstalled" }, aForbids = new string[0], bAND = true };
            return ship.GetICOs1(parts, false, false, false);
        }

        private static Plan Build(Ship ship, List<CondOwner> cos)
        {
            Plan plan = new Plan { Cos = cos };
            List<CoolantModel.Part> coolers = new List<CoolantModel.Part>(), radiators = new List<CoolantModel.Part>(), evaporators = new List<CoolantModel.Part>(), pumps = new List<CoolantModel.Part>();
            if (cos != null)
                foreach (CondOwner co in cos)
                {
                    CoolantParts.Kind kind;
                    if (co == null || co.strCODef == null || !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind)) continue;
                    Fit fit = new Fit { Co = co, Kind = kind };
                    if (kind.Does == CoolantParts.Does.Radiate)
                    {
                        fit.Place = Outside(co, kind);
                        plan.Places.Add(fit.Place);         // a broken one still stands in the way
                    }
                    if (kind.Damaged) continue;
                    Vector2[] tiles = Row(co, kind, kind.WallRow);
                    CoolantModel.Cell[] cells = new CoolantModel.Cell[tiles.Length];
                    bool aboard = true;
                    for (int i = 0; i < tiles.Length && aboard; i++)
                    {
                        int t = ship.GetTileIndexAtWorldCoords1(tiles[i]);
                        aboard = t >= 0;
                        if (aboard) cells[i] = new CoolantModel.Cell(t % ship.nCols, t / ship.nCols);
                    }
                    if (!aboard) continue;
                    fit.Part = new CoolantModel.Part { Id = co.strID, Tiles = cells };
                    switch (kind.Does)
                    {
                        case CoolantParts.Does.Cool:
                            fit.Part.Radiator = Recall(co, MemoryRadiator);
                            fit.Part.Evaporator = Recall(co, MemoryEvaporator);
                            coolers.Add(fit.Part);
                            break;
                        case CoolantParts.Does.Radiate: radiators.Add(fit.Part); break;
                        case CoolantParts.Does.Boil: evaporators.Add(fit.Part); break;
                        case CoolantParts.Does.Pump: fit.Part.Working = Runs(fit); pumps.Add(fit.Part); break;
                    }
                    plan.Fits[co.strID] = fit;
                }
            if (coolers.Count == 0) return plan;
            foreach (CoolantModel.Link l in CoolantModel.Solve(coolers, radiators, evaporators, pumps, c => Wall(ship, c)))
            {
                Fit cooler = plan.Fits[l.Cooler.Id], to = plan.Fits[l.To.Id];
                to.Serves = l;
                if (to.Kind.Does == CoolantParts.Does.Radiate) { cooler.Radiator = l; Remember(cooler.Co, MemoryRadiator, l.To.Id); }
                else { cooler.Evaporator = l; Remember(cooler.Co, MemoryEvaporator, l.To.Id); }
                if (l.Pump != null) plan.Fits[l.Pump.Id].Serves = l;
            }
            return plan;
        }

        /// <summary>Coolant runs through this tile: a wall, and not a door or hatch in one.</summary>
        private static bool Wall(Ship ship, CoolantModel.Cell c)
        {
            if (c.X < 0 || c.Y < 0 || c.X >= ship.nCols) return false;
            int t = c.Y * ship.nCols + c.X;
            Tile tile = t < ship.aTiles.Count ? ship.aTiles[t] : null;
            return tile != null && tile.IsWall && !tile.IsPortal;
        }

        private static string Recall(CondOwner co, string what)
        {
            Dictionary<string, string> map;
            string id;
            return co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Memory, out map) && map != null && map.TryGetValue(what, out id) ? id : null;
        }

        private static void Remember(CondOwner co, string what, string id)
        {
            if (co.mapGUIPropMaps == null) return;
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Memory, out map) || map == null) co.mapGUIPropMaps[Memory] = map = new Dictionary<string, string>();
            map[what] = id;
        }

        /// <summary>A row of the part's tiles in the world, from the top of its picture, however it is turned.</summary>
        private static Vector2[] Row(CondOwner co, CoolantParts.Kind kind, int row)
        {
            double[] x = new double[kind.W], y = new double[kind.W];
            Vector3 at = co.tf.position, right = co.tf.right;
            CoolantModel.Tiles(at.x, at.y, Mathf.RoundToInt(right.x), Mathf.RoundToInt(right.y), kind.W, kind.H, row, x, y);
            Vector2[] tiles = new Vector2[kind.W];
            for (int i = 0; i < kind.W; i++) tiles[i] = new Vector2((float)x[i], (float)y[i]);
            return tiles;
        }

        private static Radiators.Place Outside(CondOwner co, CoolantParts.Kind kind)
        {
            Vector2[] tiles = Row(co, kind, 0);
            Vector2 first = tiles[0], last = tiles[tiles.Length - 1];
            if (last.x + last.y < first.x + first.y) Array.Reverse(tiles);      // Ad Aspera wants them in order along the deck's own axes
            Vector3 up = co.tf.up;
            return new Radiators.Place(tiles, new Vector2(Mathf.RoundToInt(up.x), Mathf.RoundToInt(up.y)));
        }

        /// <summary>A pump or evaporator that has power and is not switched off.</summary>
        private static bool Runs(Fit f) { return f.Alive && f.Kind.On && !f.Co.HasCond(CoolantParts.OffMark) && !f.Co.HasCond("IsSignalOff"); }

        private static Fit Find(CondOwner co)
        {
            Fit f;
            Plan plan = co == null ? null : Of(co.ship);
            return plan != null && co.strID != null && plan.Fits.TryGetValue(co.strID, out f) ? f : null;
        }

        private static Fit To(CondOwner co, CoolantModel.Link link)
        {
            Fit f;
            Plan plan = link == null ? null : Of(co.ship);
            return plan != null && plan.Fits.TryGetValue(link.To.Id, out f) && f.Alive ? f : null;
        }

        // ---------------------------------------------------------------- what Ad Aspera asks

        private static Radiators.HotSide Detached(CondOwner co)
        {
            CoolantParts.Kind kind;
            if (co == null || co.strCODef == null || !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind) || kind.Does != CoolantParts.Does.Cool) return null;
            Radiators.HotSide side = new Radiators.HotSide { Plate = kind.Cooler.Plate, Missing = "No radiator in reach" };
            Fit me = Find(co);
            if (me == null) return side;
            Fit radiator = To(co, me.Radiator), evaporator = To(co, me.Evaporator);
            if (radiator != null)
            {
                if (me.Radiator.Flows)
                {
                    side.Radiator = radiator.Place;
                    side.Area = radiator.Kind.Radiator.Area * Health(radiator.Co);
                    side.Limit = radiator.Kind.Radiator.Limit;
                }
                else side.Missing = "Radiator pump off";
            }
            if (evaporator != null && me.Evaporator.Flows && Runs(evaporator))
            {
                double share;
                CondOwner canister = Canister(evaporator.Co, out share);
                if (canister != null)
                {
                    side.Boil = joules => Boil(evaporator.Co, canister, share, joules);
                    side.Dump = evaporator.Co.HasCond(CoolantParts.DumpMark);
                }
                else if (radiator == null) side.Missing = "Evaporator has no ammonia";
            }
            return side;
        }

        private static double Health(CondOwner co) { return Math.Max(0.0, Math.Min(1.0, co.GetDamageState())); }

        private static IEnumerable<Radiators.Place> Others(Ship ship)
        {
            Plan plan = Of(ship);
            return plan == null ? (IEnumerable<Radiators.Place>)None : plan.Places;
        }

        // ---------------------------------------------------------------- the evaporator

        /// <summary>The canister an evaporator feeds from, if what is in it is ammonia, near enough, and how much of it is.</summary>
        private static CondOwner Canister(CondOwner evaporator, out double share)
        {
            share = 0.0;
            CondOwner c = Fittings.VesselAt(evaporator.ship, evaporator.GetPos(CoolantParts.Feed));
            if (c == null) return null;
            FittingModel.Vessel v = Fittings.Model(c);
            double total = v.Total;
            if (!(total > 1.0)) return null;
            share = v.Of("NH3") / total;
            return share >= CoolantModel.AmmoniaShare ? c : null;
        }

        /// <summary>
        /// Boils enough for that much heat, or what there is, and lets the vapour out at the vent: overboard, or into the
        /// room there if someone has built one round it. Answers with the heat it took.
        /// </summary>
        private static double Boil(CondOwner evaporator, CondOwner canister, double share, double joules)
        {
            if (!(joules > 0.0) || canister == null || canister.bDestroyed) return 0.0;
            FittingModel.Vessel v = Fittings.Model(canister);
            double mols = Math.Min(CoolantModel.BoilMols(joules) / share, v.Total);
            if (!(mols > 0.0)) return 0.0;
            Dictionary<string, double> out1 = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, double> g in v.Mols) if (g.Value > 0.0) out1[g.Key] = g.Value / v.Total * mols;
            Room room = evaporator.ship.GetRoomAtWorldCoords1(evaporator.GetPos(CoolantParts.Vent), false);
            double moved = Fittings.Move(canister, room != null && !room.Void ? room.CO : null, out1);
            return Math.Min(joules, CoolantModel.BoilJoules(moved * share));
        }

        /// <summary>One of the evaporator's settings has been chosen.</summary>
        internal static void Done(Interaction ia)
        {
            CondOwner co = ia.objThem;
            if (co == null) return;
            string to = ia.strName.Substring(CoolantParts.EvapAction.Length);
            Set(co, CoolantParts.OffMark, to == "Off");
            Set(co, CoolantParts.DumpMark, to == "Dump");
        }

        private static void Set(CondOwner co, string cond, bool on)
        {
            if (!on) co.ZeroCondAmount(cond);
            else if (!co.HasCond(cond)) co.AddCondAmount(cond, 1.0);
        }

        // ---------------------------------------------------------------- the info panel

        private static Radiators.Row Row(string label, string help, Func<string> value) { return new Radiators.Row { Label = label, Help = help, Value = value }; }

        private const string LinkHelp = "Wall tiles the coolant runs through, and how far it can. A radiator pump on the way takes it from 8 to 16. Doors break the run.";

        private static string Length(CoolantModel.Link l)
        {
            return l == null ? "none" : l.Length + " of " + l.Limit + " tiles" + (l.Pump == null ? "" : l.Flows ? ", pumped" : ", pump off");
        }

        private static Radiators.Work Work(CondOwner radiatorOrEvaporator)
        {
            Radiators.Work work = new Radiators.Work();
            Fit me = Find(radiatorOrEvaporator), cooler;
            Plan plan = me == null || me.Serves == null ? null : Of(radiatorOrEvaporator.ship);
            if (plan != null && plan.Fits.TryGetValue(me.Serves.Cooler.Id, out cooler) && cooler.Alive) Radiators.Read(cooler.Co, out work);
            return work;
        }

        private static IEnumerable<Radiators.Row> Rows(CondOwner co)
        {
            CoolantParts.Kind kind;
            if (co == null || co.strCODef == null || !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind) || kind.Damaged) return null;
            switch (kind.Does)
            {
                case CoolantParts.Does.Cool:
                    return new[]
                    {
                        Row("Hull radiator", "The radiator this cooler is linked to: how many triangles wide, and the hottest it runs.", () => { Fit r = To(co, Link(co, false)); return r == null ? "none" : r.Kind.Radiator.Label; }),
                        Row("Link", LinkHelp, () => Length(Link(co, false))),
                    };
                case CoolantParts.Does.Radiate:
                    return new[]
                    {
                        Row("Size", "How many triangles wide, and the hottest it runs.", () => kind.Radiator.Label),
                        Row("Radiator temperature", "What its cooler is running it at. Hotter sheds more and costs the cooler more power.", () => { Radiators.Work w = Work(co); return w.HotTemp > 0.0 ? MathUtils.GetTemperatureString(w.HotTemp) : "-"; }),
                        Row("Link", LinkHelp, () => Served(co)),
                        Row("View", "How much of its view of space is lost to hull, docked ships and other radiators within ten tiles.", () => { Fit f = Find(co); return f == null ? "-" : Lost(Radiators.View(co.ship, f.Place)); }),
                    };
                case CoolantParts.Does.Pump:
                    return new[] { Row("Link", LinkHelp, () => Served(co)) };
                default:
                    return new[]
                    {
                        Row("Setting", "OFF shuts the feed. AUTO boils what the radiator cannot shed. DUMP boils it all, at twice the cooler's rate.", () => co.HasCond(CoolantParts.OffMark) ? "OFF" : co.HasCond(CoolantParts.DumpMark) ? "DUMP" : "AUTO"),
                        Row("Ammonia", "What is left in the canister against its chamber.", () => { double share; CondOwner c = Canister(co, out share); return c == null ? "none" : (Fittings.Model(c).Of("NH3") * CoolantModel.AmmoniaMolar).ToString("0") + " kg"; }),
                        Row("Boiling", "Ammonia used now.", () => (Work(co).Boiling * 3600.0 / CoolantModel.BoilHeat).ToString("0.0") + " kg/h"),
                        Row("Link", LinkHelp, () => Served(co)),
                    };
            }
        }

        private static CoolantModel.Link Link(CondOwner co, bool evaporator) { Fit f = Find(co); return f == null ? null : evaporator ? f.Evaporator : f.Radiator; }
        private static string Served(CondOwner co) { Fit f = Find(co); return f == null || f.Serves == null ? "no cooler" : Length(f.Serves); }
        private static string Lost(double view) { return view >= 0.995 ? "clear" : ((1.0 - view) * 100.0).ToString("0") + "% lost"; }
    }
}
