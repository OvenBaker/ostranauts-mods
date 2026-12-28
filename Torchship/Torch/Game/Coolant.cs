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
        // The last radiator and evaporator it had to itself, and the radiator picked by hand (absent: automatic).
        private const string MemoryRadiator = "radiator", MemoryEvaporator = "evaporator", MemoryChosen = "chosen";

        /// <summary>One fitted part.</summary>
        private sealed class Fit
        {
            internal CondOwner Co;
            internal CoolantParts.Kind Kind;
            internal CoolantModel.Part Part;
            internal Radiators.Place Place;                                     // a radiator's outer row
            internal CoolantModel.Link Radiator, Evaporator;                    // a cooler's links
            internal readonly List<CoolantModel.Link> Serves = new List<CoolantModel.Link>();       // the links to a radiator (several), an evaporator or by way of a pump
            internal bool Alive { get { return Co != null && !Co.bDestroyed && Co.ship != null; } }
        }

        private sealed class Plan
        {
            internal int Layout;
            internal Vector2 At;
            internal readonly Dictionary<string, Fit> Fits = new Dictionary<string, Fit>(StringComparer.Ordinal);
            internal readonly List<Radiators.Place> Places = new List<Radiators.Place>();
            internal List<CoolantModel.Part> Radiators, Pumps;
        }

        private static readonly ConditionalWeakTable<Ship, Plan> Plans = new ConditionalWeakTable<Ship, Plan>();
        private static readonly Radiators.Place[] None = new Radiators.Place[0];
        private static readonly KeptList parts = new KeptList(new CondTrigger { strName = "TIsTsCoolantPart", aReqs = new[] { CoolantParts.AnyPart, "IsInstalled" }, aForbids = new string[0], bAND = true });

        /// <summary>Tells Ad Aspera where our coolers' heat goes. Once, at load.</summary>
        internal static void Install()
        {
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
            plan = Build(ship, parts.On(ship));         // a wall put up changes the links, not the parts
            plan.Layout = layout;
            plan.At = ship.vShipPos;
            Plans.Remove(ship);
            Plans.Add(ship, plan);
            return plan;
        }

        private static Plan Build(Ship ship, List<CondOwner> cos)
        {
            Plan plan = new Plan();
            List<CoolantModel.Part> coolers = new List<CoolantModel.Part>(), radiators = new List<CoolantModel.Part>(), evaporators = new List<CoolantModel.Part>(), pumps = new List<CoolantModel.Part>(), condensers = new List<CoolantModel.Part>();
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
                        fit.Part.Chosen = Recall(co, MemoryChosen);
                        coolers.Add(fit.Part);
                        break;
                    case CoolantParts.Does.Radiate: radiators.Add(fit.Part); break;
                    case CoolantParts.Does.Boil: evaporators.Add(fit.Part); break;
                    case CoolantParts.Does.Pump: fit.Part.Working = Runs(fit); pumps.Add(fit.Part); break;
                    case CoolantParts.Does.Condense: fit.Part.Radiator = Recall(co, MemoryRadiator); condensers.Add(fit.Part); break;
                }
                plan.Fits[co.strID] = fit;
            }
            plan.Radiators = radiators;
            plan.Pumps = pumps;
            if (coolers.Count == 0 && condensers.Count == 0) return plan;
            // Peroxide condensers come after the coolers and never share; the coolers are only not offered a radiator that is a condenser's already.
            List<CoolantModel.Part> offered = condensers.Count == 0 ? radiators : PeroxideModel.ForCoolers(coolers, condensers, radiators, pumps, c => Wall(ship, c));
            List<CoolantModel.Link> links = CoolantModel.Solve(coolers, offered, evaporators, pumps, c => Wall(ship, c));
            if (condensers.Count > 0) links.AddRange(PeroxideModel.Links(condensers, radiators, pumps, links, c => Wall(ship, c)));
            foreach (CoolantModel.Link l in links)
            {
                Fit cooler = plan.Fits[l.Cooler.Id], to = plan.Fits[l.To.Id];
                to.Serves.Add(l);
                if (to.Kind.Does == CoolantParts.Does.Radiate) { cooler.Radiator = l; if (!l.Spare) Remember(cooler.Co, MemoryRadiator, l.To.Id); }
                else { cooler.Evaporator = l; Remember(cooler.Co, MemoryEvaporator, l.To.Id); }
                if (l.Pump != null) plan.Fits[l.Pump.Id].Serves.Add(l);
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

        /// <summary>Writes it down with the cooler, or with no id strikes it out.</summary>
        private static void Remember(CondOwner co, string what, string id)
        {
            if (co.mapGUIPropMaps == null) return;
            Dictionary<string, string> map;
            if (id == null)
            {
                if (co.mapGUIPropMaps.TryGetValue(Memory, out map) && map != null) map.Remove(what);
                return;
            }
            if (!co.mapGUIPropMaps.TryGetValue(Memory, out map) || map == null) co.mapGUIPropMaps[Memory] = map = new Dictionary<string, string>();
            map[what] = id;
        }

        /// <summary>Two new parts that belong together: the cooler starts as if it had run on that radiator before.</summary>
        internal static void Pair(CondOwner cooler, CondOwner radiator) { Remember(cooler, MemoryRadiator, radiator.strID); }

        /// <summary>A row of the part's tiles in the world, from the top of its picture, however it is turned. Of its wall row, those it claims.</summary>
        internal static Vector2[] Row(CondOwner co, CoolantParts.Kind kind, int row)
        {
            int w = row == kind.WallRow ? kind.WallW : kind.W;
            double[] x = new double[w], y = new double[w];
            Vector3 at = co.tf.position, right = co.tf.right;
            CoolantModel.Tiles(at.x, at.y, Mathf.RoundToInt(right.x), Mathf.RoundToInt(right.y), w, kind.H, row, x, y);
            Vector2[] tiles = new Vector2[w];
            for (int i = 0; i < w; i++) tiles[i] = new Vector2((float)x[i], (float)y[i]);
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

        // ---------------------------------------------------------------- a room's coolers, for the ring reactor's panel

        /// <summary>The wall coolers of a room: kW they could take out of it, kW they do and what they draw for it, evened out; their radiators, and those broken.</summary>
        internal struct Cooling { internal double Could, Does, Draws; internal int Radiators, Broken; }

        private sealed class Known { internal double Most, Does, Draws; }
        private static readonly ConditionalWeakTable<CondOwner, Known> Coolers1 = new ConditionalWeakTable<CondOwner, Known>();
        private static readonly KeptList every = new KeptList(new CondTrigger { strName = "TIsTsCoolerFitted", aReqs = new[] { "IsCooler", "IsInstalled" }, aForbids = new string[0], bAND = true });

        internal static Cooling In(Ship ship, Room room, double seconds)
        {
            Cooling all = new Cooling();
            if (ship == null || room == null || ship.LoadState < Ship.Loaded.Full) return all;
            HashSet<string> radiators = new HashSet<string>(StringComparer.Ordinal), broken = new HashSet<string>(StringComparer.Ordinal);
            double share = 1.0 - Math.Exp(-seconds / 30.0);
            foreach (CondOwner co in every.On(ship))
            {
                if (co.mapPoints == null || !co.mapPoints.ContainsKey("Cool") || ship.GetRoomAtWorldCoords1(co.GetPos("Cool"), false) != room) continue;
                Fit me = Find(co);
                Known k = Coolers1.GetOrCreateValue(co);
                Radiators.Work work = new Radiators.Work();
                bool runs = co.HasCond("IsPowered") && !co.HasCond("IsOff") && !co.HasCond("IsSignalOff") && !co.HasCond("IsDamaged");
                if (runs && Radiators.Read(co, out work) && work.Cooling > 0.0) k.Most = work.Cooling;
                k.Does += ((runs ? work.Cooling : 0.0) - k.Does) * share; k.Draws += ((runs ? work.Electric : 0.0) - k.Draws) * share;
                all.Does += k.Does / 1000.0; all.Draws += k.Draws / 1000.0;
                bool sheds = true;
                if (me != null)       // one of ours, whose radiator stands apart
                {
                    Fit to = To(co, me.Radiator);
                    sheds = to != null && me.Radiator.Flows;
                    if (to != null) radiators.Add(to.Co.strID);
                    else
                    {
                        string id = Recall(co, MemoryRadiator);
                        CondOwner was;
                        if (id != null && DataHandler.mapCOs.TryGetValue(id, out was) && was != null && was.ship == ship && was.HasCond("IsDamaged")) broken.Add(id);
                    }
                }
                // Resting, it can do what it last did; one that has not run yet, what it is rated at.
                if (sheds && runs) all.Could += (k.Most > 0.0 ? k.Most : me != null ? me.Kind.Cooler.Plate : 0.0) / 1000.0;
            }
            all.Radiators = radiators.Count; all.Broken = broken.Count;
            return all;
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
                    side.Sharing = Others(co, radiator);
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

        /// <summary>The other coolers whose coolant gets through to this radiator, or null.</summary>
        private static List<CondOwner> Others(CondOwner co, Fit radiator)
        {
            if (radiator.Serves.Count < 2) return null;
            List<CondOwner> others = new List<CondOwner>();
            foreach (Fit cooler in Coolers(radiator)) if (cooler.Co != co && cooler.Radiator.Flows) others.Add(cooler.Co);
            return others;
        }

        /// <summary>The coolers a radiator, an evaporator or a pump works for.</summary>
        private static List<Fit> Coolers(Fit part)
        {
            List<Fit> all = new List<Fit>();
            Plan plan = part == null || part.Serves.Count == 0 || part.Co == null ? null : Of(part.Co.ship);
            Fit cooler;
            if (plan != null) foreach (CoolantModel.Link l in part.Serves) if (plan.Fits.TryGetValue(l.Cooler.Id, out cooler) && cooler.Alive) all.Add(cooler);
            return all;
        }

        /// <summary>The radiator a peroxide condenser has: its place and its area as Ad Aspera counts it, less damage. Null, and why, if its heat has nowhere to go.</summary>
        internal static Radiators.Place Condensing(CondOwner condenser, out double area, out string missing)
        {
            area = 0.0;
            Fit me = Find(condenser), radiator = me == null ? null : To(condenser, me.Radiator);
            missing = radiator == null ? RowText.NoRadiator : me.Radiator.Flows ? null : RowText.PumpOff;
            if (missing != null) return null;
            area = radiator.Kind.Radiator.Area * Health(radiator.Co);
            return radiator.Place;
        }

        /// <summary>The peroxide condenser that has this radiator, or null. It never shares one, so it is then the only one on it.</summary>
        private static CondOwner Condenser(CondOwner radiator)
        {
            foreach (Fit f in Coolers(Find(radiator))) if (f.Kind.Does == CoolantParts.Does.Condense) return f.Co;
            return null;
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

        // ---------------------------------------------------------------- picking the radiator

        /// <summary>A radiator the cooler's menu offers.</summary>
        internal sealed class Offer
        {
            internal CondOwner Radiator;
            internal string Title;
        }

        /// <summary>
        /// The radiators this cooler can be given by hand, nearest first, but for the one it was given already; null if it is
        /// not a working cooler of ours. automatic: it was given one, so the way back is offered too.
        /// </summary>
        internal static List<Offer> Offers(CondOwner co, out bool automatic)
        {
            automatic = false;
            Fit me = Find(co);
            if (me == null || me.Kind.Does != CoolantParts.Does.Cool) return null;
            automatic = me.Part.Chosen != null;
            Plan plan = Of(co.ship);
            List<CoolantModel.Part> pumps = plan.Pumps.FindAll(p => plan.Fits[p.Id].Serves.TrueForAll(l => l.Cooler == me.Part));
            List<Offer> offers = new List<Offer>();
            foreach (CoolantModel.Link l in CoolantModel.InReach(me.Part, plan.Radiators, pumps, c => Wall(co.ship, c)))
            {
                Fit r = plan.Fits[l.To.Id];
                if (!r.Alive || l.To.Id == me.Part.Chosen) continue;
                bool used = r.Serves.Exists(s => s.Cooler != me.Part);
                offers.Add(new Offer { Radiator = r.Co, Title = "Radiator " + Where(co, r) + " (" + r.Kind.Radiator.Triangles + "w, " + r.Kind.Radiator.Limit.ToString("0") + " K" + (used ? ", used" : "") + ")" });
            }
            return offers;
        }

        /// <summary>Given a radiator by hand, or with null put back on automatic, which starts afresh from the nearest.</summary>
        internal static void Pick(CondOwner co, CondOwner radiator)
        {
            Fit me = Find(co);
            if (me == null || me.Kind.Does != CoolantParts.Does.Cool) return;
            if (radiator == null) Remember(co, MemoryRadiator, null);
            Remember(co, MemoryChosen, radiator == null ? null : radiator.strID);
            Plans.Remove(co.ship);
        }

        /// <summary>The radiator a cooler or a peroxide condenser runs on, or null.</summary>
        internal static CondOwner Linked(CondOwner co)
        {
            CoolantParts.Kind kind;
            if (co == null || co.strCODef == null || !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind) || kind.Does != CoolantParts.Does.Cool && kind.Does != CoolantParts.Does.Condense) return null;
            Fit r = To(co, Link(co, false));
            return r == null ? null : r.Co;
        }

        private static string Where(CondOwner cooler, Fit radiator)
        {
            Vector3 d = radiator.Co.tf.position - cooler.tf.position;
            return CoolantModel.Where(d.x, d.y);
        }

        // ---------------------------------------------------------------- the info panel

        private static Radiators.Row Row(string label, string help, Func<string> value) { return new Radiators.Row { Label = label, Help = help, Value = value }; }

        private const string LinkHelp = "Wall tiles the coolant runs through, and how far it can. A radiator pump on the way takes it from 8 to 16. Doors break the run.";
        private const string LinksHelp = LinkHelp + " With more than one cooler on it: how many links there are, and the longest, or one whose pump is off. Each cooler shows its own.";

        private static string Length(CoolantModel.Link l)
        {
            return l == null ? RowText.None : RowText.Link(l.Length, l.Limit, l.Pump != null, l.Flows);
        }

        private static string Size(RadiatorSize r) { return RowText.Size(r.Triangles, MathUtils.GetTemperatureString(r.Limit)); }

        /// <summary>What the coolers on a radiator or an evaporator put into it, together, and how many of them do.</summary>
        private static Radiators.Work Work(CondOwner radiatorOrEvaporator, out int busy)
        {
            Radiators.Work all = new Radiators.Work(), work;
            busy = 0;
            foreach (Fit cooler in Coolers(Find(radiatorOrEvaporator)))
            {
                if (!Radiators.Read(cooler.Co, out work)) continue;
                all.Boiling += work.Boiling;
                all.Shed += work.Shed;
                all.HotTemp = Math.Max(all.HotTemp, work.HotTemp);      // one radiator, one temperature; asked at different moments
                if (work.Shed > 0.0) busy++;
            }
            return all;
        }
        private static Radiators.Work Work(CondOwner radiatorOrEvaporator) { int busy; return Work(radiatorOrEvaporator, out busy); }

        private const string ViewHelp = "How much of its view of space is lost to hull, docked ships and other radiators within ten tiles. A blocked radiator sheds less, so it runs hotter, and its coolers draw more power because of that.";

        private static IEnumerable<Radiators.Row> Rows(CondOwner co)
        {
            CoolantParts.Kind kind;
            if (co == null || co.strCODef == null || !CoolantParts.Fitted.TryGetValue(co.strCODef, out kind)) return Acid.With(co, Peroxide.Rows(co) ?? Scoops.Rows(co) ?? Extractors.Rows(co));
            if (kind.Damaged) return null;
            switch (kind.Does)
            {
                case CoolantParts.Does.Cool:
                    return new[]
                    {
                        Row("Hull radiator", "The radiator this cooler runs on: how many triangles wide, and the hottest it runs. It lights up while the cooler is selected.", () => { Fit r = To(co, Link(co, false)); return r == null ? RowText.None : Size(r.Kind.Radiator); }),
                        Row("Stands", "Where that radiator is from here, in tiles. North is up.", () => { Fit r = To(co, Link(co, false)); return r == null ? RowText.Nothing : Where(co, r); }),
                        Row("Picked", "Automatic keeps the radiator it has, or takes the nearest free one in reach, or shares the nearest if none is free. The cooler's menu lists every radiator in reach to pick from by hand. While a picked one is out of reach or broken the cooler is on automatic, and it goes back to it when it can.", () => Picked(co)),
                        Row("Shared with", "Other coolers on the same radiator. It has one temperature, so with more heat to shed it runs hotter and each cooler draws more; at its limit they all move the same share of what they want.", () => Shared(co)),
                        Row("Link", LinkHelp, () => Length(Link(co, false))),
                    };
                case CoolantParts.Does.Condense:
                    return new List<Radiators.Row>(Peroxide.Rows(co))
                    {
                        Row("Hull radiator", "The radiator this condenser has to itself. Coolers choose first; a radiator it already has stays its own unless a cooler is given it by hand. It lights up while the condenser is selected.", () => { Fit r = To(co, Link(co, false)); return r == null ? RowText.None : Size(r.Kind.Radiator); }),
                        Row("Stands", "Where that radiator is from here, in tiles. North is up.", () => { Fit r = To(co, Link(co, false)); return r == null ? RowText.Nothing : Where(co, r); }),
                        Row("Link", LinkHelp, () => Length(Link(co, false))),
                    };
                case CoolantParts.Does.Radiate:
                    return new[]
                    {
                        Row("Size", "How many triangles wide, and the hottest it runs.", () => Size(kind.Radiator)),
                        Row("Coolers", "How many coolers run on it, and how many of them are putting heat into it now. A peroxide condenser has its radiator to itself.", () => { Fit f = Find(co); int busy; Work(co, out busy); return Condenser(co) != null ? RowText.HasCondenser : RowText.Coolers(f == null ? 0 : f.Serves.Count, busy); }),
                        Row("Heat", "What they put into it now, together: the heat they take from their rooms and the electricity that takes. It sheds that and any sunlight on it.", () => { CondOwner c = Condenser(co); return RowText.Watts(c != null ? Peroxide.Heat(c) : Work(co).Shed); }),
                        Row("Radiator temperature", "What its coolers are running it at. Hotter sheds more and costs them more power.", () => { CondOwner c = Condenser(co); double hot = c == null ? Work(co).HotTemp : Peroxide.Heat(c) > 0.0 ? PeroxideModel.CondenserTemp : 0.0; return hot > 0.0 ? MathUtils.GetTemperatureString(hot) : RowText.Nothing; }),
                        Row("Link", LinksHelp, () => Served(co)),
                        Row("View", ViewHelp, () => { Fit f = Find(co); return f == null ? RowText.Nothing : RowText.Lost(Radiators.View(co.ship, f.Place)); }),
                    };
                case CoolantParts.Does.Pump:
                    return new[] { Row("Link", LinksHelp, () => Served(co)) };
                default:
                    return new[]
                    {
                        Row("Setting", "OFF shuts the feed. AUTO boils what the radiator cannot shed. DUMP boils it all, at twice the cooler's rate.", () => co.HasCond(CoolantParts.OffMark) ? RowText.SwitchOff : co.HasCond(CoolantParts.DumpMark) ? RowText.Dump : RowText.Auto),
                        Row("Ammonia", "What is left in the canister against its chamber.", () => { double share; CondOwner c = Canister(co, out share); return c == null ? RowText.None : RowText.Ammonia(Fittings.Model(c).Of("NH3") * CoolantModel.AmmoniaMolar); }),
                        Row("Boiling", "Ammonia used now.", () => RowText.AnHour(Work(co).Boiling * 3600.0 / CoolantModel.BoilHeat)),
                        Row("Link", LinksHelp, () => Served(co)),
                    };
            }
        }

        private static CoolantModel.Link Link(CondOwner co, bool evaporator) { Fit f = Find(co); return f == null ? null : evaporator ? f.Evaporator : f.Radiator; }
        private static string Served(CondOwner co)
        {
            Fit f = Find(co);
            if (f == null || f.Serves.Count == 0) return RowText.NoCooler;
            if (f.Serves.Count == 1) return Length(f.Serves[0]);
            CoolantModel.Link show = f.Serves[0];           // one whose pump is off, or the longest
            foreach (CoolantModel.Link l in f.Serves) if (l.Flows != show.Flows ? !l.Flows : l.Length > show.Length) show = l;
            return RowText.Links(f.Serves.Count, show.Length, show.Limit, show.Pump != null, show.Flows);
        }

        private static string Picked(CondOwner co)
        {
            Fit f = Find(co);
            return f == null || f.Part.Chosen == null ? RowText.Automatic : f.Radiator != null && f.Radiator.To.Id == f.Part.Chosen ? RowText.ByHand : RowText.OutOfReach;
        }

        private static string Shared(CondOwner co)
        {
            Fit r = To(co, Link(co, false));
            return RowText.Others(r == null ? 0 : r.Serves.Count - 1);
        }
    }
}
