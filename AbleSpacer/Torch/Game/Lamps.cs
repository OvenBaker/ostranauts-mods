using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace AbleSpacer
{
    /// <summary>
    /// Wear on hand-held batteries is not auto-task work. The game lists a "restore" job for anything at 95% condition or
    /// worse (CondOwner.InsertUndamage), and a battery wears a little each time a tool draws on it. Crew leave the five
    /// hand-held kinds alone unless one is under Upkeep/RestoreBatteriesBelow. A broken one is a repair, not a restore, and
    /// is still listed; so is an order from the player, which does not come through here.
    /// </summary>
    [HarmonyPatch(typeof(CondOwner), "InsertUndamage")]
    internal static class BatteryWear
    {
        internal static readonly string[] Kinds = { "IsBatteryDisp01", "IsBatteryDrill01", "IsBatteryWelder01", "IsBattery04", "IsBatteryEVA" };

        private static bool Prefix(CondOwner co, bool doRepair)
        {
            try { return doRepair || co == null || !Handheld(co) || !LeaveAlone(co.GetDamageState(), Plugin.RestoreBatteriesBelow.Value); }
            catch (Exception e) { Plugin.Once("Checking a battery's wear failed", e); return true; }
        }

        private static bool Handheld(CondOwner co)
        {
            foreach (string kind in Kinds) if (co.HasCond(kind)) return true;
            return false;
        }

        /// <summary>Condition from 0 (worn out) to 1 (new); below is in percent, 0 for never.</summary>
        internal static bool LeaveAlone(double condition, float below) { return condition * 100.0 >= below || below <= 0f; }
    }

    /// <summary>
    /// The shoulder lamps and the Halvorson work lamp, made at load from the stock work lamp's own definitions, as the EVA suit
    /// locker and the tool rack are made from theirs.
    ///
    /// Shoulder lamps, a small one by Gott and a bigger one by Halvorson: each a short piece of its maker's tool battery with
    /// an LED cluster on the end (the author's words, nearly), so a sealed cell (its own StatPower, no battery inside), and a
    /// clip for it on every space suit: a slot of ours on each of the game's suit forms, so it stays when the suit is
    /// switched, damaged, taken off or hung up. They never carry IsWorkLamp01, which the stock switches and Hands Free Lamp
    /// go by. Each is charged whole in its maker's battery charger, whose filter is made to take it; the battery tests
    /// themselves are left alone, as the tools use them. The game's crew battery-swap duty takes anything pocketable that
    /// stores power for a battery (TIsPowerStorageHandheld, used nowhere else), so that test is made to refuse them.
    ///
    /// Halvorson work lamp: the stock floodlight on the Halvorson welder's battery. It keeps IsWorkLamp01, so whatever knows a work lamp knows
    /// it, and has a condition of its own that the stock switches are made to refuse: they would turn it into a Phoebus.
    /// </summary>
    internal static class Lamps
    {
        internal const string ShoulderMark = "IsAsShoulderLamp";
        internal const string Work = "ItmAsWorkLamp01", WorkOn = Work + "On", WorkMark = "IsAsWorkLamp", WorkNew = Work + "New";
        internal const string Clip = "asShoulder";
        internal const string WorkSwitchOn = "MSAsWorkLampSwitchOnAllow", WorkSwitchOff = "MSAsWorkLampSwitchOffAllow";
        internal const string WelderCell = "TIsAsPowerStorageBatteryWelder";
        private const string Stock = "ItmToolWorkLamp01", StockOn = Stock + "On", StockNew = Stock + "New", StockMark = "IsWorkLamp01", StockPower = "WorkLamp01";
        private const string WorkPower = "AsWorkLamp01";
        private const string WelderFit = "TIsFitContainerWelder01Battery", WelderMark = "IsBatteryWelder01", WelderBattery = "ItmBatteryWelder01";
        private const string Toggle = "ACTTogglePower";

        /// <summary>One maker's shoulder lamp.</summary>
        internal sealed class ShoulderLamp
        {
            /// <summary>The name its things share: "AsShoulderLamp01".</summary>
            internal readonly string Stem;
            /// <summary>The maker as written, and as the game marks its goods; what its battery is called in the tests.</summary>
            internal readonly string Maker, MakerMark, BatteryMark, BatteryFit, Desc, Sold;
            /// <summary>The cell in kWh, kilograms, price, the pool of light on the deck in tiles, and its beam against the setting's.</summary>
            internal readonly double Cell, Mass, Price, Beam;
            internal readonly float Deck;
            internal readonly string[] ChargerForms;

            internal ShoulderLamp(string number, string maker, string tool, double cell, double mass, double price, double beam, float deck, string sold, string desc)
            {
                Stem = "AsShoulderLamp" + number; Maker = maker; MakerMark = "Is" + maker; BatteryMark = "IsBattery" + tool; BatteryFit = "TIsFitContainer" + tool + "Battery";
                Cell = cell; Mass = mass; Price = price; Beam = beam; Deck = deck; Sold = sold; Desc = desc;
                string c = "ItmChargerBatt" + tool;
                ChargerForms = new[] { c, c + "Off", c + "OffLoose", c + "Dmg", c + "DmgLoose" };
            }

            internal string Off { get { return "Itm" + Stem; } }
            internal string On { get { return "Itm" + Stem + "On"; } }
            internal string SwitchOn { get { return "MS" + Stem + "SwitchOnAllow"; } }
            internal string SwitchOff { get { return "MS" + Stem + "SwitchOffAllow"; } }
            internal string Fit { get { return "TIs" + Stem; } }
            internal string ChargerFit { get { return "TIsAsFit" + Maker + "Charger"; } }
        }

        internal static readonly ShoulderLamp Gott = new ShoulderLamp("01", "Gott", "Drill01", 0.0054, 0.4, 95, 1.0, 4f, "2-4",
            "A stub of a Gott power tool battery with a cluster of LEDs on the end, on a spring clip made for the shoulder of a space suit: a wide beam ahead, a soft glow at your feet, and both hands free. The cell is sealed in and lasts about a day. When it runs down, the whole lamp goes in a Gott battery charger.");
        internal static readonly ShoulderLamp Halvorson = new ShoulderLamp("02", "Halvorson", "Welder01", 0.0108, 0.8, 140, 1.25, 5f, "1-2",
            "Halvorson's shoulder lamp, bigger than Gott's: a short length of welder battery with a cluster of LEDs on the end, on a spring clip made for the shoulder of a space suit. It throws light further and lasts about two days. When it runs down, the whole lamp goes in a Halvorson battery charger.");
        internal static readonly ShoulderLamp[] Shoulders = { Gott, Halvorson };

        /// <summary>The shoulder lamp this is one of the forms of; null for anything else.</summary>
        internal static ShoulderLamp Of(string name)
        {
            foreach (ShoulderLamp l in Shoulders) if (name == l.Off || name == l.On) return l;
            return null;
        }

        /// <summary>The stock work lamp's draw, kWh a second. Written out, not copied: Hands Free Lamp multiplies the stock one.</summary>
        internal const double Draw = 6.25e-8;
        private const string WorkDesc = "Halvorson's answer to the work lamp: an industrial floodlight that runs on the same rechargeable battery as a Halvorson friction stir welder, for more than ten days on a charge. Comes with magnetic grip feet.";

        /// <summary>Our picture, and the stock one that stands in for it if ours is missing.</summary>
        internal static readonly Dictionary<string, string> StandIn = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "ItmAsShoulderLamp01.png", "ItmToolWorkLamp01.png" }, { "ItmAsShoulderLamp01On.png", "ItmToolWorkLamp01On.png" }, { "ItmAsShoulderLamp01n.png", "ItmToolWorkLamp01n.png" },
            { "bodyAsShoulderLamp01Off.png", "blank.png" }, { "bodyAsShoulderLamp01On.png", "blank.png" },
            { "heldAsShoulderLamp01Off.png", "paperdoll/held/bodyToolWorkLamp01LOff.png" }, { "heldAsShoulderLamp01On.png", "paperdoll/held/bodyWorkLamp01L.png" },
            { "portAsShoulderLamp01Off.png", "paperdoll/held/portWorkLamp01Off.png" }, { "portAsShoulderLamp01.png", "paperdoll/held/portWorkLamp01.png" },
            { "ItmAsShoulderLamp02.png", "ItmToolWorkLamp01.png" }, { "ItmAsShoulderLamp02On.png", "ItmToolWorkLamp01On.png" }, { "ItmAsShoulderLamp02n.png", "ItmToolWorkLamp01n.png" },
            { "bodyAsShoulderLamp02Off.png", "blank.png" }, { "bodyAsShoulderLamp02On.png", "blank.png" },
            { "heldAsShoulderLamp02Off.png", "paperdoll/held/bodyToolWorkLamp01LOff.png" }, { "heldAsShoulderLamp02On.png", "paperdoll/held/bodyWorkLamp01L.png" },
            { "portAsShoulderLamp02Off.png", "paperdoll/held/portWorkLamp01Off.png" }, { "portAsShoulderLamp02.png", "paperdoll/held/portWorkLamp01.png" },
            { "HBasShoulder.png", "paperdoll/HBarmUpperL.png" }, { "HBasShoulderIcon.png", "paperdoll/HBarmUpperLIcon.png" },
            { "ItmAsWorkLamp01.png", "ItmToolWorkLamp01.png" }, { "ItmAsWorkLamp01On.png", "ItmToolWorkLamp01On.png" }, { "ItmAsWorkLamp01n.png", "ItmToolWorkLamp01n.png" },
            { "heldAsWorkLamp01Off.png", "paperdoll/held/bodyToolWorkLamp01LOff.png" }, { "heldAsWorkLamp01On.png", "paperdoll/held/bodyWorkLamp01L.png" },
            { "portAsWorkLamp01Off.png", "paperdoll/held/portWorkLamp01Off.png" }, { "portAsWorkLamp01.png", "paperdoll/held/portWorkLamp01.png" },
        };

        private static JsonCondOwner made;
        internal static int Suits, ShoulderSold, WorkSold;
        private static readonly List<JsonInteraction> Switches = new List<JsonInteraction>();

        internal static bool IsShoulderDef(string name) { return Of(name) != null; }

        /// <summary>Makes them once the game has read its data. Before the tool rack, whose list of tools names the work lamp's mark.</summary>
        internal static void Define()
        {
            try
            {
                if (DataHandler.dictCOs == null || DataHandler.dictItemDefs == null || DataHandler.dictInstallables == null || DataHandler.dictCTs == null || DataHandler.dictLoot == null
                    || DataHandler.dictInteractions == null || DataHandler.dictConds == null || DataHandler.dictSlots == null || DataHandler.dictSlotEffects == null
                    || DataHandler.dictPowerInfo == null || DataHandler.dictLights == null) return;
                JsonCondOwner have;
                if (made != null && DataHandler.dictCOs.TryGetValue(Gott.Off, out have) && ReferenceEquals(have, made)) return;
                string why = Make(Plugin.ShoulderLampsSold.Value, Plugin.HalvorsonWorkLampsSold.Value);
                if (why != null) { Plugin.Log.LogWarning("The shoulder lamps and the Halvorson work lamp are unavailable: " + why); return; }
                made = DataHandler.dictCOs[Gott.Off];
                foreach (JsonInteraction ia in Switches) Words.Parse(ia, ia.strDesc);
                Plugin.Log.LogInfo("Lamps: a shoulder clip on " + Suits + " suit forms; the shoulder lamps " + (Plugin.ShoulderLampsSold.Value ? "sold at " + ShoulderSold + " kiosks" : "not sold")
                    + ", the Halvorson work lamp " + (Plugin.HalvorsonWorkLampsSold.Value ? "sold at " + WorkSold + " kiosks." : "not sold."));
            }
            catch (Exception e) { Plugin.Once("Making the lamps failed", e); }
        }

        /// <summary>Puts the lamps in the game's data. Null when done; otherwise why nothing was changed.</summary>
        internal static string Make(bool sellShoulder, bool sellWork)
        {
            Dictionary<string, JsonCondOwner> cos = DataHandler.dictCOs;
            Dictionary<string, JsonItemDef> items = DataHandler.dictItemDefs;
            Dictionary<string, CondTrigger> cts = DataHandler.dictCTs;
            Dictionary<string, Loot> loot = DataHandler.dictLoot;
            Dictionary<string, JsonInteraction> ias = DataHandler.dictInteractions;
            Dictionary<string, JsonSlotEffects> fx = DataHandler.dictSlotEffects;

            // Everything it is made from is there, and nothing of ours is yet.
            foreach (string n in new[] { Gott.Off, Gott.On, Halvorson.Off, Halvorson.On, Work, WorkOn }) if (Has(cos, n)) return n + " is already in the game's data (another mod?)";
            foreach (string n in new[] { Stock, StockOn }) if (!Has(cos, n) || !Has(items, n)) return "the stock work lamp (" + n + ") is not in the game's data";
            foreach (ShoulderLamp l in Shoulders)
            {
                foreach (string n in l.ChargerForms) if (!Has(cos, n)) return "the " + l.Maker + " battery charger (" + n + ") is not in the game's data";
                if (!Has(cts, l.BatteryFit)) return "the test " + l.BatteryFit + " is not in the game's data";
            }
            foreach (string n in new[] { "TIsWorkLamp01On", "TIsWorkLamp01Off", WelderFit, "TIsFitContainerSolid", "TIsPowerStorageHandheld" }) if (!Has(cts, n)) return "the test " + n + " is not in the game's data";
            foreach (string n in new[] { "MSWorkLampSwitchOnAllow", "MSWorkLampSwitchOffAllow", Toggle }) if (!Has(ias, n)) return "the action " + n + " is not in the game's data";
            foreach (string n in new[] { "HeldItmToolWorkLamp01OffL", "HeldItmToolWorkLamp01OffR", "HeldLWorkLamp01On", "HeldRWorkLamp01On" }) if (!Has(fx, n)) return "the slot effect " + n + " is not in the game's data";
            if (!Has(DataHandler.dictPowerInfo, StockPower)) return "the stock work lamp's power data is not in the game's data";
            if (!Has(DataHandler.dictConds, StockMark)) return "the condition " + StockMark + " is not in the game's data";
            if (!Has(cos, WelderBattery) || !Has(loot, "ACTDestroyEmpty")) return "the welder battery or the damage loot is not in the game's data";
            if (Has(DataHandler.dictSlots, Clip)) return "the slot " + Clip + " is already in the game's data";
            List<JsonCondOwner> suits = new List<JsonCondOwner>();
            foreach (JsonCondOwner co in cos.Values) if (co != null && co.aSlotsWeHave != null && (Starts(co, "IsEVASuit") || Starts(co, "IsPSSuit"))) suits.Add(co);
            if (suits.Count == 0) return "no space suit is in the game's data";

            // Conditions.
            Mark(ShoulderMark, "Shoulder Lamp", "[us] [is] a shoulder lamp.");
            Mark(WorkMark, "Halvorson Work Lamp", "[us] [is] a Halvorson work lamp.");

            // Tests. Each is read by the next as that one is made, so they go in in this order.
            Test("TIsAsWorkLampOn", new[] { WorkMark }, new[] { "IsOff" }, null);
            Test("TIsAsWorkLampOff", new[] { WorkMark, "IsOff" }, null, null);
            Test(WelderCell, new[] { "IsPowerStorage", WelderMark }, null, null);
            foreach (ShoulderLamp l in Shoulders)
            {
                Test(l.Fit + "On", new[] { ShoulderMark, l.MakerMark }, new[] { "IsOff" }, null);
                Test(l.Fit + "Off", new[] { ShoulderMark, l.MakerMark, "IsOff" }, null, null);
                Test(l.Fit, new[] { ShoulderMark, l.MakerMark }, null, new[] { "TIsFitContainerSolid" });
                Test(l.ChargerFit, null, null, new[] { l.BatteryFit, l.Fit });
                cts[l.ChargerFit].bAND = false;                                             // either of them
            }
            Forbid("TIsWorkLamp01On", WorkMark);                                            // the stock switches make a Phoebus of whatever they switch
            Forbid("TIsWorkLamp01Off", WorkMark);
            Forbid("TIsPowerStorageHandheld", ShoulderMark);                                // crew swapping spent batteries: a lamp is not one

            // Power, and the light of a lit shoulder lamp lying on the deck.
            foreach (ShoulderLamp l in Shoulders)
            {
                JsonPowerInfo sp = Refit.Copy(DataHandler.dictPowerInfo[StockPower]);
                sp.strName = l.Stem; sp.fAmount = Draw; sp.strIntPowerOn = l.SwitchOn; sp.strIntPowerOff = l.SwitchOff; sp.strPowerSourceCT = null;
                DataHandler.dictPowerInfo[l.Stem] = sp;
                DataHandler.dictLights[l.Stem] = new JsonLight { strName = l.Stem, strColor = "HeadLamp", strImg = null, ptPos = Vector2.zero, fRadius = l.Deck };
            }
            JsonPowerInfo wp = Refit.Copy(DataHandler.dictPowerInfo[StockPower]);
            wp.strName = WorkPower; wp.fAmount = Draw; wp.strIntPowerOn = WorkSwitchOn; wp.strIntPowerOff = WorkSwitchOff; wp.strPowerSourceCT = WelderCell;
            DataHandler.dictPowerInfo[WorkPower] = wp;

            // Switches.
            Switches.Clear();
            foreach (ShoulderLamp l in Shoulders)
            {
                Switch(l.SwitchOn, "MSWorkLampSwitchOnAllow", l.Fit + "Off", l.On);
                Switch(l.SwitchOff, "MSWorkLampSwitchOffAllow", l.Fit + "On", l.Off);
            }
            Switch(WorkSwitchOn, "MSWorkLampSwitchOnAllow", "TIsAsWorkLampOff", WorkOn);
            Switch(WorkSwitchOff, "MSWorkLampSwitchOffAllow", "TIsAsWorkLampOn", Work);
            ias[Toggle].aInverse = With(ias[Toggle].aInverse, Gott.SwitchOff, Gott.SwitchOn, Halvorson.SwitchOff, Halvorson.SwitchOn, WorkSwitchOff, WorkSwitchOn);

            // In the hand, and on the clip. The shoulder lamp's own beam lights it in the hand too (ShoulderLight), so it is held as any tool is.
            foreach (ShoulderLamp l in Shoulders)
                foreach (string f in new[] { "Off", "On" })
                {
                    Held("Held" + l.Stem + f + "L", "HeldItmToolWorkLamp01OffL", "held" + l.Stem + f);
                    Held("Held" + l.Stem + f + "R", "HeldItmToolWorkLamp01OffR", "held" + l.Stem + f);
                    Clipped("Worn" + l.Stem + f, "body" + l.Stem + f);
                }
            Held("HeldAsWorkLamp01OffL", "HeldItmToolWorkLamp01OffL", "heldAsWorkLamp01Off");
            Held("HeldAsWorkLamp01OffR", "HeldItmToolWorkLamp01OffR", "heldAsWorkLamp01Off");
            Held("HeldAsWorkLamp01OnL", "HeldLWorkLamp01On", "heldAsWorkLamp01On");
            Held("HeldAsWorkLamp01OnR", "HeldRWorkLamp01On", "heldAsWorkLamp01On");
            DataHandler.dictSlots[Clip] = new JsonSlot
            {
                strName = Clip, strNameFriendly = "Shoulder Clip", strHitboxImage = "HBasShoulder", strIconImage = "HBasShoulderIcon", nItems = 1,
                nDepth = 12,                                                                // over the suit (6), a helmet and the wrist (11)
                bAlignSlot = false, bHoldSlot = false, bCarried = true, bAllowStacks = false, bHide = false,
            };
            foreach (JsonCondOwner suit in suits) suit.aSlotsWeHave = With(suit.aSlotsWeHave, Clip);
            Suits = suits.Count;

            // The shoulder lamps.
            foreach (ShoulderLamp l in Shoulders) foreach (bool on in new[] { false, true })
            {
                JsonCondOwner lamp = Copy(cos[on ? StockOn : Stock], on ? l.On : l.Off);
                lamp.strNameFriendly = l.Maker + (on ? " Shoulder Lamp" : " Shoulder Lamp (Off)");
                lamp.strDesc = l.Desc;
                lamp.aInteractions = new[] { Toggle, "EquipItem", "DropItem", "PickupItem" };
                List<string> conds = new List<string>
                {
                    ShoulderMark + "=1.0x1", l.MakerMark + "=1.0x1", "IsHandheld=1.0x1", "IsElectronic=1.0x1", "IsRigid=1.0x1", "IsSolid=1.0x1", "IsPocketable=1.0x1", "IsClippable=1.0x1", "IsTechnology=1.0x1",
                    "IsSolidState=1.0x1",                                                   // no wear from switching it, which has no restore job to put right
                    "IsPowerStorage=1.0x1", "IsPowerObservable=1.0x1", "IsCategoryTools=1.0x1",
                    "StatPower=1.0x" + Num(l.Cell), "StatPowerMax=1.0x" + Num(l.Cell), "StatMass=1.0x" + Num(l.Mass), "StatBasePrice=1.0x" + Num(l.Price), "StatDamageMax=1.0x5",
                };
                conds.AddRange(on ? new[] { "IsLightSource=1.0x1", "IsPowered=1.0x1" } : new[] { "IsOff=1.0x1", "IsOverrideOff=1.0x1" });
                lamp.aStartingConds = conds.ToArray();
                lamp.strContainerCT = null; lamp.nContainerWidth = 0; lamp.nContainerHeight = 0;
                lamp.aTickers = new[] { "Power" };
                lamp.aUpdateCommands = new[] { "Destructable,StatDamage,ACTDestroyEmpty,StatDamageMax,1.0" };
                lamp.mapGUIPropMaps = null;
                lamp.strPortraitImg = "port" + l.Stem + (on ? "" : "Off");
                string f = on ? "On" : "Off";
                lamp.mapSlotEffects = new[] { "heldL", "Held" + l.Stem + f + "L", "heldR", "Held" + l.Stem + f + "R", Clip, "Worn" + l.Stem + f };
                lamp.jsonPI = l.Stem;
                lamp.strAudioEmitter = cos[Stock].strAudioEmitter;                          // the lit stock lamp hums; this is worn all day
                cos[lamp.strName] = lamp;
                Picture(lamp.strName, on ? StockOn : Stock, l.Off + "n", on ? new[] { l.Stem } : new string[0]);
            }

            // The Halvorson work lamp.
            foreach (bool on in new[] { false, true })
            {
                JsonCondOwner stock = cos[on ? StockOn : Stock];
                JsonCondOwner lamp = Copy(stock, on ? WorkOn : Work);
                lamp.strNameFriendly = on ? "Halvorson Work Lamp" : "Halvorson Work Lamp (Off)";
                lamp.strDesc = WorkDesc;
                List<string> conds = new List<string> { WorkMark + "=1.0x1" };
                foreach (string c in stock.aStartingConds)
                {
                    string head = Refit.Head(c);
                    conds.Add(head == "IsPhoebus" ? "IsHalvorson=1.0x1" : head == "StatMass" ? "StatMass=1.0x4.0" : head == "StatBasePrice" ? "StatBasePrice=1.0x140.0" : c);
                }
                lamp.aStartingConds = conds.ToArray();
                lamp.aInteractions = (string[])stock.aInteractions.Clone();
                lamp.strContainerCT = WelderFit;
                lamp.strPortraitImg = on ? "portAsWorkLamp01" : "portAsWorkLamp01Off";
                string f = on ? "On" : "Off";
                lamp.mapSlotEffects = Remapped(stock.mapSlotEffects, "HeldAsWorkLamp01" + f + "L", "HeldAsWorkLamp01" + f + "R");
                lamp.jsonPI = WorkPower;
                cos[lamp.strName] = lamp;
                Picture(lamp.strName, on ? StockOn : Stock, "ItmAsWorkLamp01n", null);
            }
            List<JsonInstallable> jobs = new List<JsonInstallable>();
            foreach (JsonInstallable ji in DataHandler.dictInstallables.Values)
            {
                if (ji == null || (ji.strActionCO != Stock && ji.strActionCO != StockOn)) continue;
                JsonInstallable job = ji.Clone();
                job.strName = Ours(ji.strName);
                if (job.strName == ji.strName) job.strName = "As" + ji.strName;
                job.strActionCO = Ours(ji.strActionCO);
                job.strStartInstall = Ours(ji.strStartInstall);
                if (ji.aLootCOs != null) { job.aLootCOs = new string[ji.aLootCOs.Length]; for (int i = 0; i < ji.aLootCOs.Length; i++) job.aLootCOs[i] = Ours(ji.aLootCOs[i]); }
                job.strInteractionName = null;
                jobs.Add(job);
            }
            foreach (JsonInstallable job in jobs) if (!DataHandler.dictInstallables.ContainsKey(job.strName)) DataHandler.dictInstallables[job.strName] = job;

            // Loot: one of each form (the switches and the console's spawn), and the Halvorson lamp as sold, a battery in it.
            foreach (string n in new[] { Gott.Off, Gott.On, Halvorson.Off, Halvorson.On, Work, WorkOn }) loot[n] = new Loot { strName = n, strType = "item", aCOs = new[] { n + "=1.0x1" }, aLoots = new string[0] };
            loot[WorkNew] = new Loot { strName = WorkNew, strType = "item", bSuppress = true, bNested = true, aCOs = new[] { Work + "=1.0x1", WelderBattery + "=1.0x1" }, aLoots = new string[0] };

            // Each maker's charger takes that maker's shoulder lamp as well, and shows it as it shows a battery.
            foreach (ShoulderLamp l in Shoulders) foreach (string n in l.ChargerForms)
            {
                JsonCondOwner charger = cos[n];
                if (charger.strContainerCT != l.BatteryFit) continue;                           // another mod has its own ideas: leave it
                charger.strContainerCT = l.ChargerFit;
                string[] alt = charger.mapAltItemDefs;
                for (int i = 0; alt != null && i + 1 < alt.Length; i += 2)
                    if (alt[i] == l.BatteryMark) { charger.mapAltItemDefs = With(alt, ShoulderMark, alt[i + 1]); break; }
            }

            ShoulderSold = 0; WorkSold = 0;
            foreach (KeyValuePair<string, Loot> shop in loot)
            {
                if (shop.Value == null || shop.Value.aLoots == null || shop.Key == null || !shop.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                string line = Array.Find(shop.Value.aLoots, x => Refit.Head(x) == StockNew);
                if (line == null) continue;
                if (sellShoulder) { foreach (ShoulderLamp l in Shoulders) shop.Value.aLoots = With(shop.Value.aLoots, l.Off + "=1.0x" + l.Sold); ShoulderSold++; }
                if (sellWork) { shop.Value.aLoots = With(shop.Value.aLoots, WorkNew + line.Substring(StockNew.Length)); WorkSold++; }
            }
            return null;
        }

        /// <summary>One of our pictures, the first time the game asks for it: a file, then the one built in, then the stock stand-in.</summary>
        internal static void Picture(string asked, bool norm)
        {
            string stock;
            Texture2D had;
            if (asked == null || DataHandler.dictImages == null || !StandIn.TryGetValue(asked, out stock)) return;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            byte[] data = Refit.Art(asked);
            Texture2D tex;
            if (data != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                tex.LoadImage(data);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                if (norm) tex = ShaderSetup.NormalPNGtoDXTnm(tex);
                tex.name = asked;
            }
            else
            {
                if (norm && Refit.Art(asked.Substring(0, asked.Length - 5) + ".png") != null) stock = "blank.png";      // the stock shapes under our picture would be wrong
                tex = DataHandler.LoadPNG(stock, norm);
            }
            if (tex != null) DataHandler.dictImages[asked] = tex;
        }

        // ---- small steps ----
        private static bool Has<T>(Dictionary<string, T> d, string name) where T : class { T v; return d.TryGetValue(name, out v) && v != null; }
        private static string Ours(string name) { return name == null ? null : name.Replace("ToolWorkLamp01", "AsWorkLamp01"); }
        private static string Num(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
        private static bool Starts(JsonCondOwner co, string cond)
        {
            if (co.aStartingConds != null) foreach (string c in co.aStartingConds) if (Refit.Head(c) == cond) return true;
            return false;
        }
        private static string[] With(string[] list, params string[] more)
        {
            List<string> all = new List<string>(list ?? new string[0]);
            all.AddRange(more);
            return all.ToArray();
        }
        private static JsonCondOwner Copy(JsonCondOwner stock, string name)
        {
            JsonCondOwner mine = Refit.Copy(stock);
            if (Refit.JobActions != null) Refit.JobActions.SetValue(mine, null);
            mine.strName = name; mine.strCODef = null; mine.strItemDef = name;
            return mine;
        }
        private static void Mark(string name, string friendly, string desc)
        {
            JsonCond mark = Refit.Copy(DataHandler.dictConds[StockMark]);
            mark.strName = name; mark.strNameFriendly = friendly; mark.strDesc = desc;
            DataHandler.dictConds[name] = mark;
        }
        private static void Test(string name, string[] reqs, string[] forbids, string[] triggers) { DataHandler.dictCTs[name] = new CondTrigger(name, reqs, forbids, triggers, null); }
        private static void Forbid(string test, string cond)
        {
            CondTrigger ct = DataHandler.dictCTs[test];
            if (Array.IndexOf(ct.aForbids ?? new string[0], cond) < 0) ct.aForbids = With(ct.aForbids, cond);
        }
        private static void Switch(string name, string stock, string test, string gives)
        {
            JsonInteraction ia = DataHandler.dictInteractions[stock].Clone();
            ia.strName = name; ia.CTTestUs = test; ia.objLootModeSwitch = gives;
            DataHandler.dictInteractions[name] = ia;
            Switches.Add(ia);
        }
        private static void Held(string name, string stock, string picture)
        {
            JsonSlotEffects e = DataHandler.dictSlotEffects[stock].Clone();
            e.strName = name; e.strSlotImage = picture;
            DataHandler.dictSlotEffects[name] = e;
        }
        private static void Clipped(string name, string picture)
        {
            DataHandler.dictSlotEffects[name] = new JsonSlotEffects { strName = name, strSlotImage = picture, bWholeBody = true, mapMeshTextures = new string[0] };
        }
        private static void Picture(string name, string stock, string norm, string[] lights)
        {
            JsonItemDef item = Refit.Copy(DataHandler.dictItemDefs[stock]);
            item.strName = name; item.strImg = name; item.strImgNorm = norm;
            if (lights != null) item.aLights = lights;
            DataHandler.dictItemDefs[name] = item;
        }
        /// <summary>The stock slot effects with ours in the hands; anything else (another mod's clip) as it was.</summary>
        private static string[] Remapped(string[] stock, string left, string right)
        {
            string[] mine = (string[])stock.Clone();
            for (int i = 0; i + 1 < mine.Length; i += 2)
                if (mine[i] == "heldL") mine[i + 1] = left;
                else if (mine[i] == "heldR") mine[i + 1] = right;
            return mine;
        }
    }

    /// <summary>
    /// The light a shoulder lamp gives its wearer, and the switch crew throw as the helmet goes on and comes off.
    ///
    /// The game keeps its crew lights by name (Crew.AddLight, SetVis) but lights them only for six conditions of its own, and
    /// moves each by hand every frame. Ours is added beside them and set from the lamp itself: in the clip of the suit they
    /// wear, or in a hand, and on. That is looked at twice a second, and at once when a shoulder lamp is put in or taken out
    /// of any slot, which switching it also does.
    /// </summary>
    internal static class ShoulderLight
    {
        internal const string Name = "IsAsCrewShoulderLamp";
        private const float Every = 0.5f;
        private const string Chest = "RotationAdjuster/Armature/Hips/LowerSpine/Chest/";

        internal sealed class State
        {
            internal CondOwner Co;
            internal Visibility Vis;
            internal Transform Light;
            internal double Reach;
            internal float Next;
            internal int Stamp;
            internal Watch Helmet;
        }

        /// <summary>What was last seen of someone's helmet, and which lamp was on their shoulder then.</summary>
        internal struct Watch
        {
            internal bool Seen, Sealed;
            internal string Lamp;

            /// <summary>Notes the helmet as it is now: 1 if it has just been sealed, -1 if it has just come off, 0 for no change or a first look.</summary>
            internal int Note(bool on)
            {
                int turn = !Seen || on == Sealed ? 0 : on ? 1 : -1;
                Seen = true; Sealed = on;
                return turn;
            }
        }

        private static readonly Dictionary<Crew, State> All = new Dictionary<Crew, State>();
        private static int stamp;

        /// <summary>A shoulder lamp has been put in or taken out of a slot somewhere: everyone's light is looked at on the next frame.</summary>
        internal static void Wake() { stamp++; }

        internal static void Add(Crew crew)
        {
            foreach (Crew gone in new List<Crew>(All.Keys)) if (gone == null) All.Remove(gone);
            Transform at = crew.transform.Find(Chest + "Shoulder_L") ?? crew.transform.Find(Chest + "Neck/Head");
            JsonLight light = DataHandler.GetLight("HeadLamp");
            if (at == null || light == null) return;
            State s = new State();
            crew.AddLight(Name, light, "ItmLitCone04", at, out s.Vis, out s.Light, false);
            All[crew] = s;
        }

        internal static void Frame(Crew crew)
        {
            State s;
            if (!All.TryGetValue(crew, out s)) return;
            if (s.Stamp != stamp || Time.unscaledTime >= s.Next)
            {
                s.Stamp = stamp;
                s.Next = Time.unscaledTime + Every;
                Look(crew, s);
            }
            if (s.Reach > 0.0 && s.Vis != null && s.Vis.GO.activeInHierarchy)
            {
                s.Vis.Position = crew.transform.position;
                s.Vis.Rotation = crew.transform.rotation.eulerAngles.z;
            }
        }

        /// <summary>The game sizes a person's own light sprites again whenever it places them.</summary>
        internal static void Rescale(Crew crew)
        {
            State s;
            if (!All.TryGetValue(crew, out s) || s.Light == null || s.Light.parent == null) return;
            Vector3 of = s.Light.parent.lossyScale;
            s.Light.localScale = new Vector3(1f / of.x, 1f / of.y, 1f / of.z);
        }

        private static void Look(Crew crew, State s)
        {
            if (s.Co == null) s.Co = crew.GetComponent<CondOwner>();
            CondOwner co = s.Co;
            if (co == null || co.compSlots == null) return;
            CondOwner clipped = Clipped(co);
            double reach = Math.Max(Reach(clipped), Math.Max(Reach(InHand(co, "heldL")), Reach(InHand(co, "heldR"))));
            if (reach != s.Reach)
            {
                s.Reach = reach;
                crew.SetVis(Name, reach);
            }
            CondOwner player = CrewSim.coPlayer;
            if (player == null || (co != player && (co.Company == null || co.Company != player.Company))) return;
            Throw(co, clipped, ref s.Helmet);
        }

        /// <summary>
        /// On as the helmet is sealed, off as it comes off, whoever did either; nothing in between, so a switch the player
        /// throws stands. Never for anyone with auto-task off (their helmet is still followed, so turning auto-task on
        /// changes nothing by itself).
        /// </summary>
        internal static void Throw(CondOwner co, CondOwner clipped, ref Watch w)
        {
            int turn = w.Note(Outfits.HelmetOn(co));
            string before = w.Lamp;
            w.Lamp = clipped != null ? clipped.strID : null;
            if (turn == 0 || !Plugin.ShoulderLampAuto.Value || co.HasCond("IsAIManual")) return;
            if (turn > 0)
            {
                if (clipped != null && !Lit(clipped) && clipped.GetCondAmount("StatPower") > 0.0) Flip(clipped, true);
                return;
            }
            // A suit that came off in the same moment took its lamp with it.
            CondOwner lamp = clipped;
            if (lamp == null && before != null && DataHandler.mapCOs != null) DataHandler.mapCOs.TryGetValue(before, out lamp);
            if (lamp != null && Lit(lamp) && lamp.slotNow != null && lamp.slotNow.strName == Lamps.Clip) Flip(lamp, false);
        }

        /// <summary>The switch, thrown by the lamp on itself, as the game does when one runs out of power.</summary>
        private static void Flip(CondOwner lamp, bool on)
        {
            Lamps.ShoulderLamp l = Lamps.Of(lamp.strCODef);
            Interaction ia = l == null ? null : DataHandler.GetInteraction(on ? l.SwitchOn : l.SwitchOff);
            if (ia != null) lamp.QueueInteraction(lamp, ia, true);
        }

        /// <summary>How far this lights for whoever has it, in tiles: the setting is the Gott lamp's, the Halvorson lamp reaches further. 0 unless it is a lit shoulder lamp.</summary>
        private static double Reach(CondOwner lamp)
        {
            Lamps.ShoulderLamp l = Lit(lamp) ? Lamps.Of(lamp.strCODef) : null;
            return l == null ? 0.0 : Plugin.ShoulderLampReach.Value * l.Beam;
        }

        internal static bool Lit(CondOwner lamp) { return lamp != null && lamp.HasCond(Lamps.ShoulderMark) && !lamp.HasCond("IsOff"); }

        /// <summary>The lamp on the clip of the suit they are wearing. Not simply the first clip on them: they may be dragging someone in a suit.</summary>
        internal static CondOwner Clipped(CondOwner co)
        {
            CondOwner suit = Outfits.SuitOn(co);
            return suit != null && suit.compSlots != null ? First(suit.compSlots.GetSlot(Lamps.Clip)) : null;
        }

        private static CondOwner InHand(CondOwner co, string hand) { return First(co.compSlots.GetSlot(hand)); }

        private static CondOwner First(Slot slot)
        {
            if (slot != null && slot.aCOs != null) foreach (CondOwner co in slot.aCOs) if (co != null) return co;
            return null;
        }
    }

    [HarmonyPatch(typeof(Crew), "AddLamps")]
    internal static class ShoulderLightAdded
    {
        private static void Postfix(Crew __instance)
        {
            try { ShoulderLight.Add(__instance); }
            catch (Exception e) { Plugin.Once("Adding the shoulder lamp's light failed", e); }
        }
    }

    [HarmonyPatch(typeof(Crew), "Update")]
    internal static class ShoulderLightFrame
    {
        private static void Postfix(Crew __instance)
        {
            try { ShoulderLight.Frame(__instance); }
            catch (Exception e) { Plugin.Once("Setting the shoulder lamp's light failed", e); }
        }
    }

    [HarmonyPatch(typeof(Crew), "SetData")]
    internal static class ShoulderLightScale
    {
        private static void Postfix(Crew __instance)
        {
            try { ShoulderLight.Rescale(__instance); }
            catch (Exception e) { Plugin.Once("Sizing the shoulder lamp's light failed", e); }
        }
    }

    [HarmonyPatch(typeof(Slots), "SlotItem", new[] { typeof(string), typeof(CondOwner), typeof(bool) })]
    internal static class ShoulderLampSlotted
    {
        private static void Postfix(CondOwner co, bool __result) { if (__result && co != null && Lamps.IsShoulderDef(co.strCODef)) ShoulderLight.Wake(); }
    }

    [HarmonyPatch(typeof(Slots), "UnSlotItem", new[] { typeof(string), typeof(CondOwner), typeof(bool) })]
    internal static class ShoulderLampUnslotted
    {
        private static void Postfix(CondOwner __result) { if (__result != null && Lamps.IsShoulderDef(__result.strCODef)) ShoulderLight.Wake(); }
    }
}
