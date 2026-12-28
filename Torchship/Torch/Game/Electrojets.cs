using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Ostranauts.ShipGUIs.NavStation;
using Ostranauts.ShipGUIs.Utilities;

namespace Torchship
{
    /// <summary>
    /// The heaters at work: the electrojets' own, the stock Chimera's with them, and the gas heaters that serve the whole
    /// ship. GasStream keeps the ship's sums and JetStream works out how hot each jet's gas is; here is which heaters have
    /// power, and what the heat costs. Every gas heater aboard adds to one capacity, in kilowatts, wherever it stands, and
    /// a jet's own adds to what comes to it. Each loses a little of its draw to the room it stands in, on top.
    ///
    /// The game takes a ship's exhaust factor as the plain mean over its jets, which gives some of a small hot jet's heat to
    /// a strong cold one beside it. On a ship with a head of ours the mean is taken by strength, so each jet gives its own
    /// thrust and no other's.
    ///
    /// Heat is paid for as it goes into the gas, from what the heater's own power sockets are joined to, by the
    /// game's own routine for that (Powered.GatherPower): producers first, then the fullest battery. The game puts no limit
    /// on what a conduit carries or how fast a battery empties. A heater whose power is not all there gives none.
    ///
    /// A course the console flies has its thrust worked out beforehand. What was to be hot in it is paid for as it goes;
    /// what cannot be had costs the gas a cooler jet would have needed instead, and the course ends there.
    ///
    /// Computer pilots do not mind their batteries: on a ship one of them flies the Chimera is always hot and free, and no
    /// other heater works.
    /// </summary>
    internal static class Electrojets
    {
        private sealed class State { internal bool Hot; internal double Kw = -1.0; }      // Kw: at a gas heater's last burn; below 0 for none yet
        private static readonly ConditionalWeakTable<CondOwner, State> States = new ConditionalWeakTable<CondOwner, State>();
        private static readonly AccessTools.FieldRef<Powered, double> ran = AccessTools.FieldRefAccess<Powered, double>("fUpdateLast");
        private static readonly Func<Powered, double, List<CondOwner>, double> gather = AccessTools.MethodDelegate<Func<Powered, double, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "GatherPower"));
        private static readonly Func<Powered, List<CondOwner>, double> query = AccessTools.MethodDelegate<Func<Powered, List<CondOwner>, double>>(AccessTools.Method(typeof(Powered), "QueryPower"));

        internal static int Cold;               // above 0: every jet is taken as cold, for a ship's file

        private static ElectrojetModel.Head Of(CondOwner co) { ElectrojetModel.Head h; return co.strCODef != null && ElectrojetParts.Heads.TryGetValue(co.strCODef, out h) ? h : null; }
        internal static ElectrojetModel.Heater Heater(CondOwner co) { ElectrojetModel.Heater h; return co != null && co.strCODef != null && ElectrojetParts.Heaters.TryGetValue(co.strCODef, out h) ? h : null; }
        internal static bool Is(CondOwner co) { return Of(co) != null; }
        internal static bool IsHeater(CondOwner co) { return Heater(co) != null; }

        /// <summary>Set to performance, which only a jet with that mode can be. The mark stays with the part when it is taken out, sold or saved.</summary>
        private static bool Hard(CondOwner co, ElectrojetModel.Head h) { return h.Hard > 0.0 && co.HasCond(ElectrojetParts.HardMark); }
        /// <summary>The factor its own heater gives cold gas, as it is set.</summary>
        private static double Own(CondOwner co) { ElectrojetModel.Head h = Of(co); return Hard(co, h) ? h.Hard : h.Own; }
        private static double Leak(CondOwner co) { ElectrojetModel.Head h = Of(co); return Hard(co, h) ? h.HardLeak : h.Leak; }

        /// <summary>A jet's mode has been chosen from its menu.</summary>
        internal static void Done(Interaction ia)
        {
            if (ia.objThem != null) ia.objThem.SetCondAmount(ElectrojetParts.HardMark, ia.strName == ElectrojetParts.Mode + "Performance" ? 1.0 : 0.0);
        }

        /// <summary>How many of these jets take hot gas.</summary>
        internal static int Takers(List<CondOwner> jets) { return jets == null ? 0 : jets.FindAll(j => j != null && Is(j) && Of(j).Takes).Count; }

        /// <summary>A computer pilot's ship. The game never takes that mark off again, so one the player owns or stands in is the player's.</summary>
        private static bool Flown(Ship ship)
        {
            if (!ship.IsAIShip || CrewSim.coPlayer != null && CrewSim.coPlayer.OwnsShip(ship.strRegID)) return false;
            CondOwner crew = CrewSim.GetSelectedCrew();
            return crew == null || crew.ship != ship;
        }

        private static readonly ConditionalWeakTable<Ship, List<CondOwner>> Aboard = new ConditionalWeakTable<Ship, List<CondOwner>>();     // each ship's fitted heaters, which the game keeps no list of

        /// <summary>A thing has come aboard, or gone.</summary>
        internal static void Fit(Ship ship, CondOwner co, bool there)
        {
            if (!IsHeater(co)) return;
            List<CondOwner> all = Aboard.GetOrCreateValue(ship);
            all.Remove(co);
            if (there) all.Add(co);
            HeaterPipes.Change(ship, there);
        }

        /// <summary>The ship's heaters, broken and switched off ones too.</summary>
        internal static List<CondOwner> Fitted(Ship ship)
        {
            List<CondOwner> all = Aboard.GetOrCreateValue(ship);
            all.RemoveAll(c => c == null || c.bDestroyed);
            return all;
        }
        /// <summary>The ship's heaters that are whole, switched on and have their valve power.</summary>
        private static List<CondOwner> Working(Ship ship) { return Fitted(ship).FindAll(c => !c.HasCond("IsOff") && !c.HasCond("IsDamaged")); }

        private static List<CondOwner> Hot(Ship ship) { return Working(ship).FindAll(c => States.GetOrCreateValue(c).Hot); }
        /// <summary>These heaters' rating, kW.</summary>
        private static double Capacity(List<CondOwner> heaters) { double sum = 0.0; foreach (CondOwner c in heaters) sum += Heater(c).Kw; return sum; }

        /// <summary>The ship's jets and the heat there is for them, without what is in its tanks. all: with every heater that is on as if it had its power.</summary>
        internal static JetStream Stream(Ship ship, List<CondOwner> jets, bool all)
        {
            bool cold = Cold > 0, flown = !cold && Flown(ship);
            // With no head of ours, no more than a stock Chimera, the mean is the game's own.
            JetStream s = new JetStream { Jets = new JetStream.Jet[jets.Count], Plain = !jets.Exists(j => Is(j) && Of(j) != ElectrojetModel.Chimera), Kw = cold || flown ? 0.0 : Capacity(all ? Working(ship) : Hot(ship)) };
            if (cold) s.Brings = 1.0;
            for (int i = 0; i < jets.Count; i++)
            {
                ElectrojetModel.Head h = Of(jets[i]);
                double strong = GasStream.Figure(jets[i], "StatThrustStrength");
                s.Jets[i] = h == null ? new JetStream.Jet { Strength = strong, Cold = GasStream.Figure(jets[i], "StatThrustExhaustV"), Gain = 1.0 } : new JetStream.Jet
                {
                    Strength = strong,
                    Cold = flown && h == ElectrojetModel.Chimera ? h.Own : 1.0,
                    Own = !cold && !flown && (all || States.GetOrCreateValue(jets[i]).Hot) ? Own(jets[i]) : 1.0,
                    Gain = !cold && Pair(jets[i], jets) != null ? h.Gain * ElectrojetModel.Paired : h.Gain,
                    Takes = h.Takes,
                };
            }
            return s;
        }

        /// <summary>
        /// The other half of its pair: of the other kind, on, turned the same way and two tiles along the same wall. The gain
        /// is the two nozzles', so it takes no heat. jets: the ship's, which the game keeps without those that are damaged or off. Null for none.
        /// </summary>
        private static CondOwner Pair(CondOwner co, List<CondOwner> jets)
        {
            string twin = Of(co).Twin;
            if (twin == null) return null;
            return jets.Find(j =>
            {
                if (!Is(j) || Of(j).Key != twin || UnityEngine.Vector3.Dot(j.tf.right, co.tf.right) < 0.99f) return false;
                UnityEngine.Vector2 way = j.tf.position - co.tf.position;
                return Math.Abs(way.magnitude - ElectrojetModel.Apart) < 0.1 && Math.Abs(Math.Abs(UnityEngine.Vector2.Dot(way, co.tf.right)) - ElectrojetModel.Apart) < 0.1;
            });
        }

        // ---------------------------------------------------------------- the power

        /// <summary>What the head's sockets are joined to, as the game finds it.</summary>
        private static List<CondOwner> Sources(CondOwner co)
        {
            List<CondOwner> all = new List<CondOwner>();
            Powered pwr = co.Pwr;
            if (pwr == null || pwr.jsonPI == null || pwr.jsonPI.aInputPts == null) return all;
            foreach (string point in pwr.jsonPI.aInputPts)
            {
                UnityEngine.Vector2 at = co.GetPos(point);
                Tile tile = co.ship.GetTileAtWorldCoords1(at.x, at.y, true);
                if (tile == null) continue;
                foreach (Powered p in tile.aConnectedPowerCOs) if (p != null && p.CO != null && !all.Contains(p.CO)) all.Add(p.CO);
            }
            return all;
        }

        /// <summary>What they will give the heaters, kWh. Asked of each through the game, so that a battery Ad Aspera has cut out gives nothing.</summary>
        private static double Supply(CondOwner co, List<CondOwner> sources)
        {
            double all = 0.0;
            foreach (CondOwner s in sources)
            {
                double held = query(co.Pwr, new List<CondOwner> { s });
                if (held > 0.0) all += ElectrojetModel.Lends(held, s.Pwr.PowerStoredMax, s.HasCond("IsPowerGen"));
            }
            return all;
        }

        /// <summary>Takes it. The battery's own readout adds up what it is told over its last seconds as if told once a second, so it is told the energy, however short the burn.</summary>
        private static void Take(CondOwner co, List<CondOwner> sources, double kWh)
        {
            double was = ran(co.Pwr);
            ran(co.Pwr) = co.Clock.Epoch - 1.0;
            try { gather(co.Pwr, kWh, sources); }
            finally { ran(co.Pwr) = was; }
        }

        /// <summary>Once a second: which heaters of the ship's, in a jet or not, have power for a burn now. A cold one comes on only with enough for five seconds of them all, on gas that comes in cold.</summary>
        internal static void Look(Ship ship, List<CondOwner> jets)
        {
            if (jets == null || Flown(ship)) return;
            jets = jets.FindAll(j => j != null);
            JetStream.Fired f = Stream(ship, jets, true).Full();
            List<CondOwner> heaters = Working(ship);
            double power = 0.0, capacity = Capacity(heaters);
            foreach (CondOwner c in heaters) power += f.Common * Heater(c).Kw / capacity * (1.0 + Heater(c).Leak);
            for (int i = 0; i < jets.Count; i++) if (f.Own[i] > 0.0) power += f.Own[i] * (1.0 + Leak(jets[i]));
            foreach (CondOwner co in jets) if (Is(co) && Of(co).Own > 1.0) Look(co, power);
            bool any = Takers(jets) > 0;
            foreach (CondOwner c in heaters) if (any) Look(c, power); else States.GetOrCreateValue(c).Hot = false;
        }

        private static void Look(CondOwner heater, double power)
        {
            State s = States.GetOrCreateValue(heater);
            s.Hot = ElectrojetModel.On(s.Hot, Supply(heater, Sources(heater)), power);
        }

        /// <summary>Whether this heater has the power for a burn, which it then has had. If not it is cold from here on.</summary>
        private static bool Paid(CondOwner heater, double kWh, double seconds)
        {
            State s = States.GetOrCreateValue(heater);
            List<CondOwner> sources = Sources(heater);
            s.Hot = Supply(heater, sources) >= kWh;
            if (!s.Hot) return false;
            Take(heater, sources, kWh);
            s.Kw = kWh * 3600.0 / seconds;
            return true;
        }

        /// <summary>Pays for the heat of a burn, each gas heater its part by its capacity, and warms the rooms the heaters stand in. What came of the burn with the heat that could be paid for.</summary>
        internal static JetStream.Fired Pay(Ship ship, JetStream s, List<CondOwner> jets, JetStream.Fired f, double kg, double seconds, bool all)
        {
            if (Flown(ship)) return f;
            List<CondOwner> heaters = all ? Working(ship) : Hot(ship);
            double capacity = Capacity(heaters), common = 0.0;
            foreach (CondOwner c in Working(ship)) States.GetOrCreateValue(c).Kw = 0.0;
            Dictionary<Room, double> warmed = new Dictionary<Room, double>();
            Action<CondOwner, string, double> warm = (c, point, leak) =>
            {
                Room room = leak > 0.0 ? c.ship.GetRoomAtWorldCoords1(c.GetPos(point), false) : null;
                double had;
                if (room == null) return;
                warmed.TryGetValue(room, out had);
                warmed[room] = had + leak * 1000.0;
            };
            if (f.Common > 0.0)
                foreach (CondOwner c in heaters)
                {
                    double part = f.Common * Heater(c).Kw / capacity, leak = part * Heater(c).Leak;
                    if (!Paid(c, (part + leak) / 3600.0, seconds)) continue;
                    common += part;
                    warm(c, "Power", leak);
                }
            if (common < f.Common * (1.0 - 1e-9)) { s.Kw = f.Warmed * common / f.Common * JetStream.Rate * s.Taking; f = s.Burn(kg); }
            // The jets' own heaters next: what they add goes by the gas that did arrive. A jet warms the room it is worked from.
            bool unpaid = false;
            for (int i = 0; i < jets.Count; i++)
            {
                if (!(f.Own[i] > 0.0)) continue;
                double leak = f.Own[i] * Leak(jets[i]);
                if (Paid(jets[i], (f.Own[i] + leak) / 3600.0, seconds)) warm(jets[i], "use", leak);
                else { s.Jets[i].Own = 1.0; unpaid = true; }
            }
            foreach (KeyValuePair<Room, double> w in warmed) Peroxide.Sky.Give(w.Key, ship, w.Value, seconds);
            return unpaid ? s.Burn(kg) : f;
        }

        /// <summary>Which jets had the ordinary gas of a burn, and which heaters, a jet's own or the ship's, were heating it. paid: after Pay; otherwise nothing was heated but a computer pilot's Chimera, which always is.</summary>
        internal static Acid.Drawn Drew(Ship ship, JetStream s, List<CondOwner> jets, JetStream.Fired f, bool paid)
        {
            bool flown = Flown(ship);
            Acid.Drawn d = new Acid.Drawn { Jets = jets, Gas = s.Gassed(f), Heating = new bool[jets.Count], Hot = new bool[jets.Count] };
            for (int i = 0; i < jets.Count; i++)
            {
                d.Heating[i] = flown ? Of(jets[i]) == ElectrojetModel.Chimera : paid && f.Own[i] > 0.0;
                d.Hot[i] = s.Jets[i].Takes;
            }
            if (flown || !paid || !(f.Common > 0.0)) return d;
            d.Heaters = Working(ship).FindAll(c => States.GetOrCreateValue(c).Kw > 0.0);
            d.Need = f.Warmed * JetStream.Rate * s.Taking;
            return d;
        }

        // ---------------------------------------------------------------- a plotted course

        private sealed class Plan { internal GasStream.Reading Was; internal double At; }         // the ship's jets and heat when it was plotted; when the game last moved the ship along it
        private static readonly ConditionalWeakTable<NavData, Plan> Plans = new ConditionalWeakTable<NavData, Plan>();
        private static NavData course;
        /// <summary>How long the step along the course is, s.</summary>
        internal static double Step;

        /// <summary>Whether the game is moving this ship along its course.</summary>
        internal static bool Coursing(Ship ship) { return course != null && ship.objSS != null && ship.objSS.NavData == course; }

        /// <summary>
        /// The exhaust factor the course counts on from each jet; and no more is heated for it than was then. A course read
        /// from a save does not say: as hot as the heaters that are on can make it, so that it is never cheaper for it.
        /// </summary>
        internal static double[] Meant(GasStream.Reading r)
        {
            GasStream.Reading was = Plans.GetOrCreateValue(course).Was;
            double[] all = r.Stream.Full().Factors, then = was == null ? null : was.Stream.Full().Factors;
            if (was == null) return all;
            r.Stream.Kw = Math.Min(r.Stream.Kw, was.Stream.Kw);
            for (int i = 0; i < all.Length; i++)
                if (Is(r.Parts[i]))
                {
                    int n = was.Parts.IndexOf(r.Parts[i]);
                    all[i] = n < 0 ? 1.0 : then[n];
                    r.Stream.Jets[i].Own = n < 0 ? 1.0 : Math.Min(r.Stream.Jets[i].Own, was.Stream.Jets[n].Own);
                    if (n >= 0) r.Stream.Jets[i].Gain = Math.Min(r.Stream.Jets[i].Gain, was.Stream.Jets[n].Gain);
                }
            return all;
        }

        [HarmonyPatch(typeof(NavData), MethodType.Constructor, typeof(Ship))]
        internal static class PlotPatch
        {
            private static void Postfix(NavData __instance, Ship ship)
            {
                try { Plans.GetOrCreateValue(__instance).Was = GasStream.Read(ship); } catch (Exception e) { Failed(e); }
            }
        }

        [HarmonyPatch(typeof(NavData), "TimeAdvance")]
        internal static class CoursePatch
        {
            private static void Prefix(NavData __instance)
            {
                course = __instance;
                Plan p = Plans.GetOrCreateValue(__instance);
                double now = StarSystem.fEpoch;
                Step = p.At > 0.0 && now > p.At ? now - p.At : 1.0;
                p.At = now;
            }
            private static Exception Finalizer(Exception __exception) { course = null; return __exception; }
        }

        // ---------------------------------------------------------------- the Chimera in saves

        [HarmonyPatch(typeof(CondOwner), "SetData")]
        internal static class ReadPatch
        {
            private static void Postfix(CondOwner __instance, JsonCondOwnerSave jCOSIn)
            {
                KeyValuePair<string, string>[] lines;
                string[] ours;
                if (jCOSIn == null || __instance.strCODef == null) return;
                if (ElectrojetParts.Changed.TryGetValue(__instance.strCODef, out lines))
                    foreach (KeyValuePair<string, string> l in lines) __instance.SetCondAmount(TankModel.Head(l.Value), TankModel.Amount(l.Value));
                // One of ours from a save of an earlier build has that build's thrust and price.
                if (ElectrojetParts.Figures.TryGetValue(__instance.strCODef, out ours))
                    foreach (string l in ours) __instance.SetCondAmount(TankModel.Head(l), TankModel.Amount(l));
            }
        }

        [HarmonyPatch(typeof(CondOwner), "GetJSONSave")]
        internal static class WritePatch
        {
            private static void Postfix(CondOwner __instance, JsonCondOwnerSave __result)
            {
                KeyValuePair<string, string>[] lines;
                if (__result == null || __result.aConds == null || __instance.strCODef == null || !ElectrojetParts.Changed.TryGetValue(__instance.strCODef, out lines)) return;
                foreach (KeyValuePair<string, string> l in lines)
                    for (int i = 0; i < __result.aConds.Length; i++)
                        if (TankModel.Head(__result.aConds[i]) == TankModel.Head(l.Key)) __result.aConds[i] = l.Key;
            }
        }

        /// <summary>
        /// The exhaust sum for the file of a ship with a Chimera, from the parts in it: with the game's own figure for the
        /// Chimera (stock), as files are kept, or with ours, for a ship held as a record; by strength with a head of ours in it. NaN for a ship without one, or one whose parts do not add up to its jets.
        /// </summary>
        internal static double Summed(JsonShip file, bool stock)
        {
            if (file == null || file.aItems == null || file.nRCSCountRaw == 0 || ElectrojetParts.Changed.Count == 0) return double.NaN;
            double sum = 0.0, weighed = 0.0, strong = 0.0; int jets = 0; bool chimera = false, ours = false;
            foreach (JsonItem item in file.aItems)
            {
                string name = item == null ? null : item.strName;
                if (name == null) continue;
                double strength, factor = Listed(name, out strength);
                if (double.IsNaN(factor)) continue;
                jets++;
                if (name == ElectrojetParts.Miura)
                {
                    chimera = true;
                    if (stock) foreach (KeyValuePair<string, string> l in ElectrojetParts.Changed[name]) if (TankModel.Head(l.Key) == "StatThrustExhaustV") factor = TankModel.Amount(l.Key);
                }
                else if (ElectrojetParts.Heads.ContainsKey(name)) ours = true;
                sum += factor; weighed += strength * factor; strong += strength;
            }
            if (!chimera || jets != file.nRCSCountRaw) return double.NaN;
            return ours ? weighed / strong * jets : sum;
        }

        /// <summary>A definition's exhaust factor and strength, if it is a jet the game would count; otherwise NaN.</summary>
        private static double Listed(string name, out double strength)
        {
            strength = 1.0;
            JsonCondOwner co;
            if (name.IndexOf("RCS", StringComparison.Ordinal) < 0 && !ElectrojetParts.Heads.ContainsKey(name) || !DataHandler.dictCOs.TryGetValue(name, out co) || co == null || co.aStartingConds == null) return double.NaN;
            bool jet = false, fitted = false; double factor = 1.0;
            foreach (string line in co.aStartingConds)
                switch (TankModel.Head(line))
                {
                    case "IsRCSCluster": jet = true; break;
                    case "IsInstalled": fitted = true; break;
                    case "IsOff": return double.NaN;
                    case "StatThrustExhaustV": factor = TankModel.Amount(line); break;
                    case "StatThrustStrength": strength = TankModel.Amount(line); break;
                }
            return jet && fitted ? factor : double.NaN;
        }

        // ---------------------------------------------------------------- the info panel

        private const string Room = " The heaters leave a battery's last tenth alone, and come back on once there is power for five seconds of them all.";

        internal static IEnumerable<AdAspera.Radiators.Row> Rows(CondOwner co)
        {
            ElectrojetModel.Head h = Of(co);
            List<AdAspera.Radiators.Row> rows = new List<AdAspera.Radiators.Row> { Peroxide.Row("Heat", "The push it gets out of a kilogram of gas now, an S-Lift's being 1. It is the same on any order: a harder burn only takes more gas and power." + (h.Own > 1.0 ? Room : ""), () => { string why; return Warmth(co, out why); }), Peroxide.Row("Limited by", LimitHelp, () => { string why; Warmth(co, out why); return why; }) };
            if (h.Hard > 0.0) rows.Add(Peroxide.Row("Mode", "Set from its menu. Stock: " + PartFigures.Text(h.Own) + " times plain gas on its own heater, and " + PartFigures.Text(100.0 * h.Leak) + "% of the heater's draw warms the room. Performance: " + PartFigures.Text(h.Hard) + " times, and " + PartFigures.Text(100.0 * h.HardLeak) + "%.", () => Hard(co, h) ? RowText.Performance : RowText.Stock));
            if (h.Twin != null) rows.Add(Peroxide.Row("Pair", "With one of the other kind two tiles along the same wall, facing the same way and switched on, each pushes " + Math.Round(100.0 * (ElectrojetModel.Paired - 1.0)) + "% harder, for no more power. One neighbour is enough.", () =>
            {
                GasStream.Reading r = GasStream.Read(co.ship);
                CondOwner twin = r == null || !r.Parts.Contains(co) ? null : Pair(co, r.Parts);
                return twin == null ? RowText.No : RowText.Twin(Of(twin).Called);
            }));
            return rows;
        }

        private const string LimitHelp = "What keeps its gas from being hotter: power for its own heater or, for a jet that takes hot gas, the gas heaters and peroxide aboard and the power for those heaters. On a ship that a computer pilot has only a Chimera is hot. Nothing: it is as hot as it gets.";

        /// <summary>What it gets out of its gas, and what keeps that from being more.</summary>
        private static string Warmth(CondOwner co, out string why)
        {
            ElectrojetModel.Head h = Of(co);
            GasStream.Reading r = GasStream.Read(co.ship);
            int i = r == null ? -1 : r.Parts.IndexOf(co);
            why = RowText.Nothing;
            if (i < 0 || co.HasCond("IsOff")) return RowText.Off;
            bool flown = Flown(co.ship), own = h.Own > 1.0;
            JetStream.Fired f = r.Stream.Full();
            double factor = f.Factors[i];
            why = flown ? h == ElectrojetModel.Chimera ? RowText.NotLimited : RowText.ComputerPilot : h.Takes && f.Arrives > JetStream.Limit - 1e-6 ? RowText.NotLimited : own ? States.GetOrCreateValue(co).Hot ? RowText.NotLimited : RowText.ShortOfPower
                : Working(co.ship).Count == 0 ? r.Stream.Peroxide > 0.0 ? RowText.LittleHotGas : RowText.NoHotGas : Hot(co.ship).Count == 0 ? RowText.HeatersShort : Idle(co.ship) > 0 ? Off(co.ship) : RowText.FewHeaters;
            return RowText.Push(factor);
        }

        /// <summary>How many of the ship's heaters are broken, off or without power.</summary>
        private static int Idle(Ship ship) { return Fitted(ship).Count - Hot(ship).Count; }
        private static string Off(Ship ship) { return RowText.HeatersOff(Idle(ship)); }

        /// <summary>
        /// The stream of hot gas as the jets get it, and how many heaters are not hot: "jet gas x1.47, 1 heater off". What a
        /// jet's own heater adds is on its own panel. Null where nothing is meant to heat the stream: no jet that depends on it, no gas heater, no peroxide.
        /// </summary>
        internal static string Told(Ship ship)
        {
            GasStream.Reading r = GasStream.Read(ship);
            if (r == null || !(r.Stream.Taking > 0.0)) return null;
            if (!(r.Stream.Flow > 0.0) && Fitted(ship).Count == 0 && !r.Parts.Exists(j => Is(j) && Of(j).Takes && !(Of(j).Own > 1.0))) return null;
            return ElectrojetModel.Gas(r.Stream.Full().Arrives) + (Idle(ship) > 0 ? ", " + Off(ship) : "");
        }

        internal static IEnumerable<AdAspera.Radiators.Row> HeaterRows(CondOwner co)
        {
            // One stream goes to them all, so it has to bring what the jet with the least heat of its own is short of.
            Func<double> need = () =>
            {
                GasStream.Reading r = GasStream.Read(co.ship);
                double most = 0.0;
                if (r == null) return 0.0;
                foreach (CondOwner j in r.Parts) if (Is(j) && Of(j).Takes) most = Math.Max(most, JetStream.Heat(JetStream.Limit) - JetStream.Heat(Own(j)));
                return most * JetStream.Rate * r.Stream.Taking;
            };
            return new[]
            {
                Peroxide.Row("Heater", "Whether it has power to heat gas now." + Room, () =>
                {
                    if (co.HasCond("IsDamaged")) return RowText.Broken;
                    if (co.HasCond("IsOff")) return RowText.Off;
                    GasStream.Reading r = GasStream.Read(co.ship);
                    if (r == null || !(r.Stream.Taking > 0.0)) return RowText.ColdNoJet;
                    if (Flown(co.ship)) return RowText.ColdPilot;
                    return States.GetOrCreateValue(co).Hot ? RowText.Hot : RowText.ColdPower;
                }),
                Peroxide.Row("Ship's heaters", "What all the gas heaters aboard that are on are rated for.", () => RowText.Kw(Capacity(Working(co.ship)))),
                Peroxide.Row("Jets can use", "What brings the gas of every jet that takes it to " + PartFigures.Text(JetStream.Limit) + " times plain gas, with the jets' own heaters adding theirs. No heater takes it further. Peroxide gives part of it.", () => RowText.Kw(need())),
                Peroxide.Row("Last burn", "What it drew the last time the jets fired. Pushing in several directions at once draws more. Between burns it draws nothing.", () => RowText.Drew(States.GetOrCreateValue(co).Kw)),
            };
        }

        /// <summary>The nav console's reserves panel says it under the ship's power.</summary>
        [HarmonyPatch(typeof(NavModReserves), "SetPower")]
        internal static class PanelHeaters
        {
            private static void Postfix(CondOwner ___COSelf, TMPro.TMP_Text ___txtPower)
            {
                try { string told = ___COSelf == null || ___txtPower == null ? null : Told(___COSelf.ship); if (told != null) ___txtPower.text += "\n" + told; }
                catch (Exception e) { Failed(e); }
            }
        }

        private static void Failed(Exception e) { Report.Once("The electrojets failed", e); }
    }
}
