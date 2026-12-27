// Larder: food worth stocking a fridge for.
// The stock game has two kinds of food and nothing spoils. This adds a middle kind, provisions:
// sealed ready-to-eat meals ordered at a station's refuel kiosk and delivered to the fridge. They
// and hot street food keep only so long, far longer when cold. Packaged meals never spoil.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Larder
{
    [BepInPlugin(Guid, "Larder", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.badmojo.ostranauts.larder";
        public const string Version = "0.4.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, NeedsPower, DiscardLeftovers;
        internal static ConfigEntry<float> RoomLife, ChilledLife, HotHours, BurnHours, FridgeWatts, MealPrice, BoxPrice, BoxHours;
        internal static ConfigEntry<int> SpareBoxes;
        internal static ConfigEntry<string> ArtFolder;
        internal static ConfigEntry<int> MealsPerSlot;
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private float next;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Provisions, spoilage and the kiosk order. Off: the mod does nothing, and food already aboard stops ageing.");
            RoomLife = Num("Keeping", "RoomLife", 24f, 1f, 1000f, "Hours a provisions meal or street food keeps at room temperature.");
            ChilledLife = Num("Keeping", "ChilledLife", 120f, 1f, 5000f, "Hours it keeps chilled: in a powered fridge, or in a room between 0 and 8 °C.");
            HotHours = Num("Keeping", "HotHours", 3f, 0.1f, 100f, "Hours street food stays hot after you first bring it aboard. Hot, it is the best meal there is; after that it eats like provisions.");
            BurnHours = Num("Keeping", "BurnHours", 2f, 0.1f, 100f, "Hours below freezing or in vacuum before food is freezer-burnt. Burnt food is safe but no better than a packaged meal.");
            MealsPerSlot = Config.Bind("Keeping", "MealsPerSlot", 4,
                new ConfigDescription("How many provisions meals of one kind stack in a single slot. The game's packaged meals stack four. Takes effect when the game starts.", new AcceptableValueRange<int>(1, 10)));
            NeedsPower = Config.Bind("Fridge", "NeedsPower", true, "A fridge only chills while it can draw power from the wall behind it. Off: every undamaged fridge chills.");
            FridgeWatts = Num("Fridge", "Watts", 120f, 0f, 5000f, "What a fridge draws while it chills.");
            DiscardLeftovers = Config.Bind("Fridge", "DiscardLeftovers", true, "A fridge on your own ship has Discard Leftovers in its menu: what has spoiled, that and what should be eaten soon, or every provisions meal and street food in it. Packaged meals, snacks and anything else stay. Turning it on takes effect when the game starts. Off: not offered.");
            MealPrice = Num("Kiosk", "MealPrice", 95f, 0f, 5000f, "What a station charges for one provisions meal.");
            BoxPrice = Num("Kiosk", "BoxPrice", 6f, 0f, 500f, "What each provisions box costs. An order comes in boxes when it is bigger than the chilling fridges can take.");
            BoxHours = Num("Kiosk", "BoxHours", 8f, 0f, 200f, "Hours a provisions box holds its contents chilled after delivery.");
            SpareBoxes = Config.Bind("Kiosk", "SpareBoxes", 3,
                new ConfigDescription("How many boxes one order may fill, beyond what goes into the fridges. Boxes are set down in the ship's trade zone, or a stockpile zone if it has no trade zone.", new AcceptableValueRange<int>(0, 20)));
            ArtFolder = Config.Bind("Art", "Folder", "", "A folder of PNGs that replace the built-in pictures, named as the items are (ItmLdMealBurrito.png, ItmLdMealBurritoPort.png). Empty: the Larder folder beside the plugin. Read when the game starts.");
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Larder " + Version + " loaded.");
        }

        private ConfigEntry<float> Num(string section, string key, float value, float min, float max, string about)
        {
            return Config.Bind(section, key, value, new ConfigDescription(about, new AcceptableValueRange<float>(min, max)));
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 4f;
            if (!Enabled.Value) return;
            try { Keeping.Sweep(); }
            catch (Exception e) { Once("Ageing the food failed", e); }
        }

        internal static void Once(string what, Exception e)
        {
            if (Reported.Add(what)) Log.LogError(what + ": " + e);
        }
    }

    /// <summary>The new things: seven provisions meals, two snacks, and the box an oversized order comes in.</summary>
    internal static class Stock
    {
        internal const string MealStem = "ItmLdMeal", SnackStem = "ItmLdSnack", Box = "ItmLdBox01", BoxFit = "TIsLdFitBox";
        internal const int BoxSlots = 4;
        internal static int MealStack { get { return Plugin.MealsPerSlot.Value; } }
        private static bool made;

        // code, the stock item whose layout and in-hand art it borrows, shown name, description,
        // whose picture stands in until its own is drawn ("" = has its own), and the stations that pack it ("" = all)
        private static readonly string[][] Meals =
        {
            new[] { "Burrito", "ItmFoodHot03", "Provisions: Burrito in a Sleeve", "Rice, beans and seared beef, rolled tight and sealed in a tear-down sleeve. Made this morning by somebody who cooks for a living. Eats one-handed at any acceleration, and nothing escapes.", "", "" },
            new[] { "MeatPie", "ItmFoodHot02", "Provisions: Hand Pie", "A sealed pastry case around minced beef and gravy thick enough to stay put, in a paper bag folded over and stuck down. Engineered so the first bite does not empty it.", "", "" },
            new[] { "Adobo", "ItmFoodHot04", "Provisions: Adobo Rice Box", "Pork braised dark in soy and vinegar, pressed over rice in a square box. The kitchens that came out with the first Filipino crews never left, and there is one at every port. This is what they send you away with.", "NoodleBox", "" },
            new[] { "SuyaWrap", "ItmFoodHot03", "Provisions: Suya Wrap", "Chicken in a peanut and yaji rub, rolled in flatbread with raw onion and sealed in printed paper. As much chicken as the kebab is. The spice survives refrigeration. The onion makes itself known.", "", "OKLG" },
            new[] { "JollofBox", "ItmFoodHot04", "Provisions: Jollof Tub", "Rice cooked down in tomato and roasted pepper until it sticks to itself, with a sachet of the breakers' chili vinegar under the lid. The best part is the layer from the bottom of the pot, and the cook knows it.", "", "OKLG" },
            new[] { "NoodleBox", "ItmFoodHot05", "Provisions: M\u00e1l\u00e0 Noodle Tray", "Noodles in a pink peppercorn sauce that numbs the lips first and burns second, in a tray under a clear lid with a fork clipped beneath. Xinhua cooking, Hangzhou spice. The lid peels back a third of the way and no further, which is the entire design.", "", "MHNG,MSUZ" },
            new[] { "Bao", "ItmFoodHot06", "Provisions: Steamed Bao, Four to a Clamshell", "Four buns of barbecue pork in a clamshell that holds each one in its own dimple. Soft, a little sweet, and gone in eight bites.", "", "MHNG,MSUZ" },
            new[] { "Chili", "ItmFoodHot04", "Provisions: Red Bean Chili Tub", "Red beans and ground beef in a chile sauce thick enough to stand a spoon in. Tharsis cooks it for people who work outside, and it shows.", "JollofBox", "MTRS,MLAB,MTAM" },
            new[] { "Croque", "ItmFoodHot02", "Provisions: Pressed Croque", "Ham, cheese and mustard between two slices, pressed flat on a hot plate until the edges seal. Voltaire will tell you it is a simple thing done properly. It travels in a waxed sleeve and is better for an hour's rest.", "MeatPie", "MVOL" },
            new[] { "Feijoada", "ItmFoodHot04", "Provisions: Feijoada Tub", "Black beans stewed slow with smoked sausage, a strip of rice down one side to keep the peace. Heavier than it looks. Plan the next hour accordingly.", "JollofBox", "VENC,VCBR,VORB" },
            new[] { "PizzaFold", "ItmFoodHot01", "Provisions: Herb Flatbread, Folded", "A thin flatbread folded over soft cheese, fresh herbs and a few edible flowers, in a card sleeve with a window. Newcal is the one place with restaurants, and it wants you to know.", "", "VNCA" },
            new[] { "Tamale", "ItmFoodHot03", "Provisions: Green Chile Tamale", "Corn masa round green chile and shredded pork, steamed in its husk and tied at both ends. The husk is the packaging and always was. Port Mojave has not improved on it and has stopped trying.", "SuyaWrap", "BCER" },
            new[] { "Zongzi", "ItmFoodHot03", "Provisions: Zongzi", "A pyramid of sticky rice round a savoury centre of bean and mushroom, wrapped in leaf and tied with string. Dense enough to ignore free fall entirely.", "Burrito", "BCRS" },
            new[] { "Mooncake", "ItmFoodHot06", "Provisions: Mooncakes, Two to a Box", "Two pressed cakes with a sweet bean paste centre, each moulded with a rabbit nobody on Luna will explain. They keep better than anything else in the pack.", "Bao", "EJDR" },
            new[] { "TeaEggs", "ItmFoodHot06", "Provisions: Tea Eggs, Three to a Pouch", "Three eggs steeped in Tripura black tea until the shells crack and the whites marble brown. Nobody has asked what lays them. Salty, smoky, and oddly calming.", "Bao", "HQCH" },
            new[] { "Empanada", "ItmFoodHot01", "Provisions: Empanadas, Two to a Sleeve", "Two crimped half-moons filled with prawn, pepper and onion. Europa farms more water than anywhere, and this is where it goes. The crimp is the handle.", "PizzaFold", "JPTN,JATL" },
            new[] { "Bannock", "ItmFoodHot02", "Provisions: Bannock and Smoked Fish", "A thick round of fried bread, split and filled with smoked fish, wrapped in waxed paper. Fort Simpson food: plain, filling, and no apology offered.", "MeatPie", "JFTS" },
            new[] { "Biscuit", "ItmFoodHot02", "Provisions: Biscuit and Country Ham", "A tall soft biscuit round one slice of ham cured hard with salt. Virginia makes them by the tray before first shift. Drink something with it.", "MeatPie", "SVIR" },
        };
        private static readonly string[][] Snacks =
        {
            new[] { "Bar", "ItmTrencherAcceptableAlgae", "Snack: Future Foods Protein Bar", "Compressed protein from the makers of Trenchers, with a flavour printed on the wrapper. Takes the edge off for an hour or two. Keeps for ever, which tells you something.", "", "18" },
            new[] { "Jerky", "ItmTrencherMysteryMeatInSurpriseSauce", "Snack: Peppered Jerky", "Strips of beef, dried hard, salted and rolled in cracked pepper. Something to chew on a short hop. Not a meal.", "", "22" },
            new[] { "Crisps", "ItmTrencherSweetPotatoCakeGardenSalad", "Snack: Nest\u00e9gg Herb-and-Dairy Crisps", "Thin baked crisps dusted with the famous flakes, in a tube that closes again. Costs twice what the bar does and knows it.", "Bar", "38" },
        };
        internal static readonly Dictionary<string, string> StandIn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string[]> Packs = new Dictionary<string, string[]>();     // meal -> station codes, empty = everywhere

        /// <summary>The meals a station's galley packs: the common ones and its own.</summary>
        internal static List<string> Menu(string station)
        {
            string code = station ?? "";
            int cut = code.IndexOf('_');
            if (cut > 0) code = code.Substring(0, cut);
            List<string> menu = new List<string>();
            foreach (string meal in MealNames)
            {
                string[] where;
                if (!Packs.TryGetValue(meal, out where) || where.Length == 0 || Array.IndexOf(where, code) >= 0) menu.Add(meal);
            }
            return menu;
        }

        private const string MealNote = "\n\nProvisions: fresh food, sealed to eat under thrust or on the float. Keeps about a day in the warm and several in a fridge. Do not let it freeze.";
        private const string SnackNote = "\n\nA snack: about half a meal.";

        internal static readonly List<string> MealNames = new List<string>();

        internal static bool IsMeal(CondOwner co) { return co != null && co.strCODef != null && co.strCODef.StartsWith(MealStem, StringComparison.Ordinal); }
        internal static bool IsSnack(CondOwner co) { return co != null && co.strCODef != null && co.strCODef.StartsWith(SnackStem, StringComparison.Ordinal); }
        internal static bool IsStreet(CondOwner co) { return co != null && co.strCODef != null && co.strCODef.StartsWith("ItmFoodHot", StringComparison.Ordinal); }
        internal static bool Perishable(CondOwner co) { return IsMeal(co) || IsStreet(co); }

        internal static T Copy<T>(T of) where T : class
        {
            return (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(of, null);
        }

        private static string[] Conds(string[] had, string[] drop, params string[] add)
        {
            List<string> conds = new List<string>();
            foreach (string c in had ?? new string[0])
                if (c != null && !Array.Exists(drop, d => c.StartsWith(d + "=", StringComparison.Ordinal))) conds.Add(c);
            conds.AddRange(add);
            return conds.ToArray();
        }

        /// <summary>Data only: this runs on the game's loading thread.</summary>
        internal static bool Loaded;          // the game has finished reading its data files

        internal static bool Ready()
        {
            // Not before the game's own data is all in: it is read on another thread, and a look
            // taken part-way through finds half the stock items and none of the kiosks.
            if (!Loaded) return false;
            if (DataHandler.dictCOs == null || DataHandler.dictCTs == null || DataHandler.dictLoot == null) return false;
            if (made && DataHandler.dictCOs.ContainsKey(Box)) return true;
            try
            {
                MealNames.Clear();
                Packs.Clear();
                StandIn.Clear();
                foreach (string[] m in Meals)
                {
                    JsonCondOwner like;
                    if (!DataHandler.dictCOs.TryGetValue(m[1], out like) || like == null) continue;
                    JsonCondOwner mine = Copy(like);
                    mine.strName = MealStem + m[0];
                    mine.strNameFriendly = m[2];
                    mine.strNameShort = "Provisions";
                    mine.strDesc = m[3] + MealNote;
                    mine.nStackLimit = MealStack;
                    mine.aStartingConds = Conds(like.aStartingConds, new[] { "IsFoodPrepared", "StatBasePrice" }, "StatBasePrice=1.0x95");
                    Pictured(mine, like.strItemDef);
                    Held(mine, like.strName);
                    DataHandler.dictCOs[mine.strName] = mine;
                    MealNames.Add(mine.strName);
                    Packs[mine.strName] = m[5].Length == 0 ? new string[0] : m[5].Split(',');
                    if (m[4].Length > 0) StandIn[mine.strName] = MealStem + m[4];
                }
                foreach (string[] s in Snacks)
                {
                    JsonCondOwner like;
                    if (!DataHandler.dictCOs.TryGetValue(s[1], out like) || like == null) continue;
                    JsonCondOwner mine = Copy(like);
                    mine.strName = SnackStem + s[0];
                    mine.strNameFriendly = s[2];
                    mine.strNameShort = "Snack";
                    mine.strDesc = s[3] + SnackNote;
                    mine.nStackLimit = 8;
                    mine.aStartingConds = Conds(like.aStartingConds, new[] { "StatBasePrice", "StatMass" }, "StatBasePrice=1.0x" + s[5], "StatMass=1.0x0.06");
                    Pictured(mine, like.strItemDef);
                    Held(mine, like.strName);
                    DataHandler.dictCOs[mine.strName] = mine;
                    if (s[4].Length > 0) StandIn[mine.strName] = SnackStem + s[4];
                }

                // The box: food only, four slots, two-handed, and it goes inside nothing but a rack.
                if (!DataHandler.dictCTs.ContainsKey(BoxFit))
                    DataHandler.dictCTs[BoxFit] = new CondTrigger { strName = BoxFit, aReqs = new[] { "IsFood" } };
                JsonCondOwner crate;
                if (DataHandler.dictCOs.TryGetValue("ItmCrate01", out crate) && crate != null)
                {
                    JsonCondOwner box = Copy(crate);
                    box.strName = Box;
                    box.strNameFriendly = "Provisions Box";
                    box.strNameShort = "Box";
                    box.strDesc = "A foam-lined carton, the kind a station galley packs a ship's order into. It holds food and nothing else, keeps it cool for a working shift, and is not built to be used twice.";
                    box.strContainerCT = BoxFit;
                    box.nContainerHeight = 2;
                    box.nContainerWidth = 2;
                    box.aInteractions = new[] { "Inventory", "DropItem", "PickupItem" };
                    box.mapGUIPropMaps = null;
                    box.aStartingConds = Conds(crate.aStartingConds,
                        new[] { "IsOversized", "IsLockPIN", "IsRakow", "IsWaterproof", "IsSalvageValueHigh", "IsShipSpecialItem", "StatBasePrice", "StatMass", "StatDamageMax", "IsCategoryTools" },
                        "IsCumbersome=1.0x1.0", "StatBasePrice=1.0x6", "StatMass=1.0x0.6", "StatDamageMax=1.0x3");
                    Pictured(box, "ItmFoodHot01");            // one tile on the deck, as a meal is
                    DataHandler.dictCOs[Box] = box;
                }

                // The fridge takes its power from the wall behind it, as other wall-backed fittings do.
                JsonCondOwner fridge;
                if (DataHandler.dictCOs.TryGetValue("ItmFridge01", out fridge) && fridge != null
                    && !Array.Exists(fridge.mapPoints ?? new string[0], p => p != null && p.StartsWith(PowerA + ",", StringComparison.Ordinal)))
                {
                    List<string> points = new List<string>(fridge.mapPoints ?? new string[0]);
                    points.Add(PowerA + ",-24,8");
                    points.Add(PowerB + ",-24,-8");
                    fridge.mapPoints = points.ToArray();
                }
                // And it is a powered fitting in the game's own sense, so it shows a power input, a
                // draw on the power view and an "unpowered" alert like anything else on the grid.
                if (fridge != null && DataHandler.dictPowerInfo != null)
                {
                    DataHandler.dictPowerInfo[FridgePower] = new JsonPowerInfo
                    {
                        strName = FridgePower,
                        aInputPts = new[] { PowerA, PowerB },
                        fAmount = Plugin.FridgeWatts.Value / 3.6e6,          // kWh a second
                        strIntPowerOn = "",
                        strIntPowerOff = "",
                        strUsePowerCT = "TIsReadyUsePower",
                        bAllowExtPower = true,
                    };
                    fridge.jsonPI = Plugin.NeedsPower.Value && Plugin.FridgeWatts.Value > 0f ? FridgePower : null;
                }

                Leftovers.Make();

                // Packaged meals and snacks wherever the stations sell supplies.
                int shelves = 0;
                foreach (KeyValuePair<string, Loot> l in DataHandler.dictLoot)
                {
                    if (l.Value == null || l.Key.IndexOf("SupplyKiosk", StringComparison.Ordinal) < 0 || !l.Key.EndsWith("Inv", StringComparison.Ordinal)) continue;
                    List<string> has = new List<string>(l.Value.aCOs ?? new string[0]);
                    int before = has.Count;
                    foreach (string[] s in Snacks) Shelf(has, SnackStem + s[0], "=1.0x6-12");
                    foreach (string t in Trenchers) if (DataHandler.dictCOs.ContainsKey(t)) Shelf(has, t, "=1.0x3-6");
                    if (has.Count == before) continue;
                    l.Value.aCOs = has.ToArray();
                    shelves++;
                }
                made = true;
                Plugin.Log.LogInfo("Defined " + MealNames.Count + " provisions meals, " + Snacks.Length + " snacks and the provisions box; packaged food stocked at " + shelves + " supply kiosks.");
                return true;
            }
            catch (Exception e) { Plugin.Once("Defining the food failed", e); return false; }
        }

        private static readonly string[] Trenchers =
        {
            "ItmTrencherAcceptableAlgae", "ItmTrencherChipotlePorkCheeseSpread", "ItmTrencherKungPaoChicken", "ItmTrencherMysteryMeatInSurpriseSauce",
            "ItmTrencherNachoFiesta", "ItmTrencherPizzaPouch", "ItmTrencherSpicyBuffaloWings", "ItmTrencherSweetPotatoCakeGardenSalad",
        };

        internal const string PowerA = "LdPowerA", PowerB = "LdPowerB", FridgePower = "LdFridge01";

        /// <summary>Give a new thing its own picture on the deck and its own portrait, on the layout of a stock item.</summary>
        private static void Pictured(JsonCondOwner mine, string likeItem)
        {
            JsonItemDef like;
            if (DataHandler.dictItemDefs == null || likeItem == null || !DataHandler.dictItemDefs.TryGetValue(likeItem, out like) || like == null) return;
            JsonItemDef def = Copy(like);
            def.strName = mine.strName;
            def.strImg = mine.strName;
            def.strImgNorm = "blank";
            def.strImgDamaged = "";
            DataHandler.dictItemDefs[def.strName] = def;
            mine.strItemDef = def.strName;
            mine.strPortraitImg = mine.strName + "Port";
        }

        /// <summary>Its own picture in the hand on the paper doll, where it would otherwise show the stock item it was modelled on.</summary>
        private static void Held(JsonCondOwner mine, string likeItem)
        {
            if (DataHandler.dictSlotEffects == null) return;
            foreach (string side in new[] { "L", "R" })
            {
                JsonSlotEffects stock;
                if (!DataHandler.dictSlotEffects.TryGetValue("Held" + likeItem + side, out stock) || stock == null) return;
                JsonSlotEffects held = stock.Clone();
                held.strName = "Held" + mine.strName + side;
                held.strSlotImage = mine.strName + "Held";
                held.bWholeBody = true;
                held.bMirror = side == "R";
                DataHandler.dictSlotEffects[held.strName] = held;
            }
            mine.mapSlotEffects = new[] { "heldL", "Held" + mine.strName + "L", "heldR", "Held" + mine.strName + "R" };
        }

        /// <summary>One of this mod's pictures, made the first time the game asks for it (which it does on the main thread).</summary>
        internal static void Picture(string asked)
        {
            if (asked == null || DataHandler.dictImages == null || !asked.StartsWith("ItmLd", StringComparison.Ordinal)) return;
            Texture2D had;
            if (DataHandler.dictImages.TryGetValue(asked, out had) && had != null) return;
            byte[] data = Art(asked);
            if (data == null) return;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            tex.LoadImage(data);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = asked;
            DataHandler.dictImages[asked] = tex;
        }

        /// <summary>
        /// A picture's bytes. A PNG of that name in the art folder wins, so new art can be tried by
        /// dropping it in and restarting. Then the one built in. Then, for an item with no picture of
        /// its own yet, the built-in picture of the item standing in for it.
        /// </summary>
        private static byte[] Art(string asked)
        {
            try
            {
                string folder = Plugin.ArtFolder.Value;
                if (string.IsNullOrEmpty(folder)) folder = Path.Combine(BepInEx.Paths.PluginPath, "Larder");
                string file = Path.Combine(folder, asked);
                if (File.Exists(file)) return File.ReadAllBytes(file);
            }
            catch (Exception e) { Plugin.Once("Reading a picture from the art folder failed", e); }
            byte[] own = BuiltIn(asked);
            if (own != null) return own;
            string tail = asked.EndsWith("Port.png", StringComparison.Ordinal) ? "Port.png" : asked.EndsWith("Held.png", StringComparison.Ordinal) ? "Held.png" : ".png";
            string item = asked.Substring(0, asked.Length - tail.Length), other;
            return StandIn.TryGetValue(item, out other) ? BuiltIn(other + tail) : null;
        }

        private static byte[] BuiltIn(string name)
        {
            using (Stream s = typeof(Stock).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                byte[] data = new byte[s.Length];
                s.Read(data, 0, data.Length);
                return data;
            }
        }

        private static void Shelf(List<string> has, string name, string count)
        {
            if (!has.Exists(x => x != null && x.Contains(name + "="))) has.Add(name + count);
        }
    }

    [HarmonyPatch(typeof(DataHandler), "PrepareInteractionInflections")]
    internal static class DataRead
    {
        private static void Postfix() { Stock.Loaded = true; Stock.Ready(); }
    }

    [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
    internal static class DataPicture
    {
        private static void Prefix(string strFileName)
        {
            try { Stock.Picture(strFileName); }
            catch (Exception e) { Plugin.Once("Making one of the food pictures failed", e); }
        }
    }

    [HarmonyPatch(typeof(DataHandler), "GetCondOwner", new[] { typeof(string), typeof(string), typeof(string), typeof(bool), typeof(string), typeof(JsonCondOwnerSave), typeof(string), typeof(Transform) })]
    internal static class DataAsked
    {
        private static void Prefix(string strCO)
        {
            if (strCO != null && strCO.StartsWith("ItmLd", StringComparison.Ordinal)) Stock.Ready();
        }
    }

    /// <summary>How fresh each perishable is. Kept on the item itself, so it goes into the save with it.</summary>
    internal static class Keeping
    {
        internal enum State { Hot, Fresh, Soon, Spoiled, Burnt }
        private const string Key = "Larder", Born = "born", Seen = "seen", Age = "age", Burn = "burn";
        private const double Chilled = 277.0, FreezeBelow = 268.0, ChillBelow = 281.0, HotAbove = 303.0, Body = 295.0;
        private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        private static CondTrigger food, fridges;
        private static readonly HashSet<string> Told = new HashSet<string>();
        private static readonly Dictionary<string, bool> Cold = new Dictionary<string, bool>();     // fridge id -> chilling
        private static double lastSweep = -1.0;

        internal static double Now { get { return StarSystem.fEpoch; } }

        private static double Get(CondOwner co, string what, double otherwise)
        {
            Dictionary<string, string> map;
            string said;
            double value;
            if (co.mapGUIPropMaps != null && co.mapGUIPropMaps.TryGetValue(Key, out map) && map != null && map.TryGetValue(what, out said)
                && double.TryParse(said, NumberStyles.Float, Plain, out value)) return value;
            return otherwise;
        }

        private static void Set(CondOwner co, string what, double value)
        {
            if (co.mapGUIPropMaps == null) co.mapGUIPropMaps = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> map;
            if (!co.mapGUIPropMaps.TryGetValue(Key, out map) || map == null) co.mapGUIPropMaps[Key] = map = new Dictionary<string, string>();
            map[what] = value.ToString("0.####", Plain);
        }

        internal static void Start(CondOwner co)
        {
            Set(co, Born, Now); Set(co, Seen, Now); Set(co, Age, 0.0); Set(co, Burn, 0.0);
        }

        internal static State Of(CondOwner co)
        {
            double born = Get(co, Born, -1.0);
            if (born < 0.0) return Stock.IsStreet(co) ? State.Hot : State.Fresh;
            if (Get(co, Burn, 0.0) >= Plugin.BurnHours.Value) return State.Burnt;
            double age = Get(co, Age, 0.0), life = Plugin.RoomLife.Value;
            if (age >= life) return State.Spoiled;
            if (Stock.IsStreet(co) && (Now - born) / 3600.0 < Plugin.HotHours.Value) return State.Hot;
            return age >= life * 0.6 ? State.Soon : State.Fresh;
        }

        /// <summary>The temperature this item is kept at, in kelvin; 0 for vacuum.</summary>
        private static double Temperature(CondOwner co)
        {
            CondOwner outer = co;
            for (int depth = 0; depth < 12 && outer.objCOParent != null; depth++)
            {
                outer = outer.objCOParent;
                if (outer.HasCond("IsHuman")) return Body;                  // in a pocket, inside the suit
                if (outer.HasCond("IsFridge01"))
                {
                    bool cold;
                    if (!outer.HasCond("IsDamaged") && outer.HasCond("IsInstalled") && (!Plugin.NeedsPower.Value || (Cold.TryGetValue(outer.strID, out cold) && cold))) return Chilled;
                }
                if (outer.strCODef == Stock.Box && (Now - Get(outer, Born, -1e12)) / 3600.0 < Plugin.BoxHours.Value) return Chilled;
            }
            if (outer.ship == null || outer.tf == null) return Body;
            Room room = outer.ship.GetRoomAtWorldCoords1(outer.tf.position, false);
            if (room == null || room.Void || room.CO == null) return 0.0;
            if (room.CO.GetCondAmount("StatGasPressure") < 1.0) return 0.0;
            double t = room.CO.GetCondAmount("StatGasTemp");
            return t > 1.0 ? t : Body;
        }

        /// <summary>Bring one item's clock up to now.</summary>
        internal static void Touch(CondOwner co)
        {
            if (co == null || !Stock.Perishable(co)) return;
            if (Get(co, Born, -1.0) < 0.0) { Start(co); Name(co); return; }
            double hours = Math.Max(0.0, Now - Get(co, Seen, Now)) / 3600.0;
            Set(co, Seen, Now);
            if (hours <= 0.0) return;
            State before = Of(co);
            double t = Temperature(co);
            if (t < FreezeBelow) Set(co, Burn, Get(co, Burn, 0.0) + hours);
            else
            {
                double rate = t < ChillBelow ? Plugin.RoomLife.Value / Math.Max(1.0, Plugin.ChilledLife.Value) : t > HotAbove ? 2.0 : 1.0;
                Set(co, Age, Get(co, Age, 0.0) + hours * rate);
            }
            State after = Of(co);
            if (after != State.Hot && co.HasCond("IsFoodPrepared")) co.ZeroCondAmount("IsFoodPrepared");
            if (after != before || after != State.Hot) Name(co);
        }

        private static void Name(CondOwner co)
        {
            JsonCondOwner def;
            if (DataHandler.dictCOs == null || !DataHandler.dictCOs.TryGetValue(co.strCODef, out def) || def == null || def.strNameFriendly == null) return;
            string suffix = "";
            switch (Of(co))
            {
                case State.Fresh: suffix = Stock.IsStreet(co) ? " (Cold)" : ""; break;
                case State.Soon: suffix = " (Eat Soon)"; break;
                case State.Spoiled: suffix = " (Spoiled)"; break;
                case State.Burnt: suffix = " (Freezer-Burnt)"; break;
            }
            string name = def.strNameFriendly + suffix;
            if (co.strNameFriendly != name) co.strNameFriendly = name;
        }

        internal static bool Mine(Ship ship)
        {
            CondOwner player = CrewSim.coPlayer;
            return ship != null && player != null && ship.strRegID != null && player.OwnsShip(ship.strRegID);
        }

        internal static List<CondOwner> Fridges(Ship ship)
        {
            if (fridges == null) fridges = new CondTrigger("LdFridges", new[] { "IsFridge01", "IsInstalled" }, new[] { "IsDamaged" }, null, null);
            List<CondOwner> found = new List<CondOwner>();
            foreach (CondOwner f in ship.GetCOs(fridges, false, false, true))
                if (f != null && f.objContainer != null) found.Add(f);
            return found;
        }

        /// <summary>The fridges that are cold now: the only ones a delivery goes into.</summary>
        internal static List<CondOwner> Chilling(Ship ship)
        {
            List<CondOwner> cold = new List<CondOwner>();
            foreach (CondOwner f in Fridges(ship))
            {
                bool on;
                if (!Plugin.NeedsPower.Value || (Cold.TryGetValue(f.strID, out on) && on)) cold.Add(f);
            }
            return cold;
        }

        internal static void Sweep()
        {
            if (!Stock.Loaded || Stock.MealNames.Count == 0) return;
            double now = Now;
            double dt = lastSweep < 0.0 ? 0.0 : Math.Min(600.0, Math.Max(0.0, now - lastSweep));
            lastSweep = now;
            if (CrewSim.coPlayer == null) return;
            List<Ship> ships = CrewSim.GetAllLoadedShips();
            if (ships == null) return;
            if (food == null) food = new CondTrigger("LdFood", new[] { "IsFood" }, null, null, null);
            foreach (Ship ship in ships)
            {
                if (!Mine(ship)) continue;
                foreach (CondOwner fridge in Fridges(ship)) Chill(ship, fridge, dt);
                foreach (CondOwner co in ship.GetCOs(food, true, false, true))
                {
                    if (co == null || !Stock.Perishable(co)) continue;
                    Touch(co);
                    if (co.aStack == null) continue;
                    foreach (CondOwner under in co.aStack)
                        if (under != null && under != co) Touch(under);
                }
            }
        }

        /// <summary>A fridge chills while it can pay for it from a power source wired to the wall behind it.</summary>
        private static void Chill(Ship ship, CondOwner fridge, double dt)
        {
            bool cold = !Plugin.NeedsPower.Value || Plugin.FridgeWatts.Value <= 0f;
            if (!cold && fridge.Pwr != null && fridge.Pwr.jsonPI != null && fridge.Pwr.jsonPI.strName == Stock.FridgePower)
            {
                // The game does the drawing. A fridge from an older save has no power ticker of its
                // own, so it is told here that it is due to draw; it pays for the time since it last did.
                if (!fridge.HasCond("IsReadyUsePower")) fridge.SetCondAmount("IsReadyUsePower", 1.0);
                cold = fridge.HasCond("IsPowered");
            }
            else if (!cold && fridge.tf != null)
            {
                double need = Plugin.FridgeWatts.Value * dt / 3.6e6;            // kWh
                // The two wall tiles behind it. A fridge made before the points were added works them out from its facing.
                List<Vector2> behind = new List<Vector2>();
                if (fridge.mapPoints != null && fridge.mapPoints.ContainsKey(Stock.PowerA))
                {
                    behind.Add(fridge.GetPos(Stock.PowerA));
                    behind.Add(fridge.GetPos(Stock.PowerB));
                }
                else
                {
                    behind.Add(fridge.tf.position + fridge.tf.rotation * new Vector3(-1.5f, 0.5f, 0f));
                    behind.Add(fridge.tf.position + fridge.tf.rotation * new Vector3(-1.5f, -0.5f, 0f));
                }
                foreach (Vector2 at in behind)
                {
                    Tile tile = ship.GetTileAtWorldCoords1(at.x, at.y, true, true);
                    if (tile == null || tile.aConnectedPowerCOs == null) continue;
                    foreach (Powered source in tile.aConnectedPowerCOs)
                    {
                        if (source == null || source.CO == null || source.CO == fridge) continue;
                        if (source.CO.GetCondAmount("StatPower") <= need + 1e-9) continue;
                        if (need > 0.0) source.CO.AddCondAmount("StatPower", -need);
                        cold = true;
                        break;
                    }
                    if (cold) break;
                }
            }
            Cold[fridge.strID] = cold;
            if (Told.Add(fridge.strID + cold))
                Plugin.Log.LogInfo("Fridge on " + ship.strRegID + (cold ? " is chilling." : " has no power to draw from the wall behind it. Food inside keeps as it would on a shelf."));
            if (fridge.mapInfo != null) fridge.mapInfo["Status"] = cold ? "Chilling" : "No power: warm inside";
        }
    }

    /// <summary>Food of different freshness does not go in one stack.</summary>
    [HarmonyPatch(typeof(CondOwner), "CanStackOnItem")]
    internal static class Stacks
    {
        private static void Postfix(CondOwner __instance, CondOwner objIncoming, ref int __result)
        {
            try
            {
                if (__result <= 0 || !Plugin.Enabled.Value || !Stock.Perishable(__instance)) return;
                if (Keeping.Of(__instance) != Keeping.Of(objIncoming)) __result = 0;
            }
            catch (Exception e) { Plugin.Once("Checking a stack of food failed", e); }
        }
    }

    /// <summary>
    /// Eating. The game has two outcomes: plain food, and "prepared" food with the tasty-meal lift.
    /// Provisions eat as plain food and then get half the prepared lift here. Spoiled food turns the
    /// stomach. A snack gives back most of what a full packaged meal would have.
    /// </summary>
    [HarmonyPatch(typeof(Interaction), "ApplyEffects")]
    internal static class Eaten
    {
        internal struct Meal { public CondOwner Eater; public Keeping.State State; public bool Perishable, Snack; public string What; }

        private static void Prefix(Interaction __instance, bool isCancelIa, out Meal __state)
        {
            __state = new Meal();
            try
            {
                if (isCancelIa || !Plugin.Enabled.Value || __instance == null || __instance.strName == null) return;
                if (!__instance.strName.StartsWith("SeekFoodAllowDirect", StringComparison.Ordinal)) return;
                CondOwner eaten = __instance.objUs, eater = __instance.objThem;
                if (eaten == null || eater == null) return;
                bool perishable = Stock.Perishable(eaten), snack = Stock.IsSnack(eaten);
                if (!perishable && !snack) return;
                if (perishable) Keeping.Touch(eaten);
                __state = new Meal { Eater = eater, Perishable = perishable, Snack = snack, State = perishable ? Keeping.Of(eaten) : Keeping.State.Fresh, What = eaten.strNameShort };
            }
            catch (Exception e) { Plugin.Once("Judging a meal failed", e); }
        }

        private static void Postfix(Meal __state)
        {
            try
            {
                CondOwner eater = __state.Eater;
                if (eater == null) return;
                if (__state.Snack)
                {
                    eater.AddCondAmount("StatFood", 3.0);
                    eater.AddCondAmount("StatSatiety", -3.0);
                    return;
                }
                switch (__state.State)
                {
                    case Keeping.State.Fresh:
                    case Keeping.State.Soon:
                        eater.AddCondAmount("StatFood", -2.0);
                        eater.AddCondAmount("StatMeaning", -9.0);
                        eater.AddCondAmount("StatSelfRespect", -4.0);
                        break;
                    case Keeping.State.Spoiled:
                        eater.AddCondAmount("StatFood", 3.0);
                        eater.AddCondAmount("Nausea", 1.0);
                        eater.LogMessage("That had turned.", "Bad", eater.strID);
                        break;
                }
            }
            catch (Exception e) { Plugin.Once("A meal's after-effects failed", e); }
        }
    }

    /// <summary>The order: how much is aboard, how much fits, and putting it away.</summary>
    internal static class Order
    {
        internal static string Label(int room) { return "Provisions (fridge room " + room + ")"; }

        private static int Units(CondOwner holder)
        {
            int n = 0;
            foreach (CondOwner inside in holder.objContainer.GetCOs(true))
                if (Stock.IsMeal(inside)) n += Math.Max(1, inside.StackCount);
            return n;
        }

        private static int Free(CondOwner holder)
        {
            if (holder.objContainer.gridLayout == null) return 0;
            int used = 0, spare = 0;
            foreach (CondOwner inside in holder.objContainer.GetCOs(true))
            {
                if (inside == null) continue;
                used++;
                if (Stock.IsMeal(inside)) spare += Math.Max(0, Stock.MealStack - Math.Max(1, inside.StackCount));
            }
            return Math.Max(0, holder.objContainer.gridLayout.gridMaxSpace - used) * Stock.MealStack + spare;
        }

        /// <summary>Meals in the chilling fridges, room left in them, and the most one order may bring.</summary>
        internal static void Measure(Ship ship, out int aboard, out int room, out int most)
        {
            aboard = 0; room = 0;
            foreach (CondOwner f in Keeping.Chilling(ship)) { aboard += Units(f); room += Free(f); }
            Vector2 at;
            most = room + (Spot(ship, 0, out at) ? Plugin.SpareBoxes.Value * Stock.BoxSlots * Stock.MealStack : 0);
        }

        internal static int Boxes(int bought, int room)
        {
            int over = bought - room;
            return over <= 0 ? 0 : (over + Stock.BoxSlots * Stock.MealStack - 1) / (Stock.BoxSlots * Stock.MealStack);
        }

        /// <summary>
        /// Where a box is set down: the ship's loading area, which is its trade zone, one tile per box.
        /// Without a trade zone, a stockpile zone. Without either there is nowhere to leave freight.
        /// </summary>
        internal static bool Spot(Ship ship, int which, out Vector2 at)
        {
            at = Vector2.zero;
            try
            {
                foreach (string kind in new[] { "IsZoneBarter", "IsZoneStockpile" })
                {
                    List<JsonZone> zones = ship.GetZones(kind, CrewSim.coPlayer, false);
                    if (zones == null) continue;
                    foreach (JsonZone zone in zones)
                    {
                        if (zone == null || zone.aTiles == null || zone.aTiles.Length == 0) continue;
                        at = ship.GetWorldCoordsAtTileIndex1(zone.aTiles[which % zone.aTiles.Length]);
                        return true;
                    }
                }
            }
            catch (Exception e) { Plugin.Once("Finding the loading area failed", e); }
            return false;
        }

        /// <summary>Chilling fridges first. The rest comes in boxes set down in the loading area.</summary>
        internal static int Deliver(Ship ship, string station, int meals, out int chilled, out int boxed)
        {
            boxed = 0; chilled = 0;
            Stock.Ready();
            List<CondOwner> fridges = Keeping.Chilling(ship);
            List<string> menu = Stock.Menu(station);
            if (menu.Count == 0) return 0;
            int put = 0;
            List<CondOwner> boxes = new List<CondOwner>();
            int pick = UnityEngine.Random.Range(0, menu.Count);
            for (int guard = 0; guard < 2000 && put < meals; guard++)
            {
                // A full slot of one dish before the next, so a mixed order does not leave half-empty slots.
                CondOwner meal = DataHandler.GetCondOwner(menu[(pick + put / Stock.MealStack) % menu.Count]);
                if (meal == null) break;
                Keeping.Start(meal);
                // Every fridge is tried for every meal, and then every box already opened: a holder
                // with no free slot can still have room on a stack of the same dish.
                CondOwner left = meal;
                foreach (CondOwner fridge in fridges)
                {
                    left = fridge.objContainer.AddCO(left);
                    if (left == null) { chilled++; break; }
                }
                if (left != null)
                    foreach (CondOwner box in boxes)
                    {
                        left = box.objContainer.AddCO(left);
                        if (left == null) break;
                    }
                if (left != null)
                {
                    Vector2 at;
                    CondOwner fresh = Spot(ship, boxes.Count, out at) ? DataHandler.GetCondOwner(Stock.Box) : null;
                    if (fresh == null || fresh.objContainer == null) { left.Destroy(); break; }
                    Keeping.Start(fresh);
                    ship.DropCO(fresh, at);
                    boxes.Add(fresh);
                    left = fresh.objContainer.AddCO(left);
                    if (left != null) { left.Destroy(); break; }
                }
                put++;
            }
            boxed = boxes.Count;
            return put;
        }
    }

    /// <summary>The kiosk screen's own parts, reached by name since they are private.</summary>
    internal static class Kiosk
    {
        internal static readonly ConditionalWeakTable<GUIStationRefuel, GUIStationRow> Rows = new ConditionalWeakTable<GUIStationRefuel, GUIStationRow>();
        internal static readonly ConditionalWeakTable<GUIStationRefuel, int[]> Room = new ConditionalWeakTable<GUIStationRefuel, int[]>();
        private static readonly Type T = typeof(GUIStationRefuel);
        internal static readonly FieldInfo List = AccessTools.Field(T, "tfList"), After = AccessTools.Field(T, "rowLifeN2"),
            ShipField = AccessTools.Field(T, "ship"), Grand = AccessTools.Field(T, "txtTotal"), LifeTotal = AccessTools.Field(T, "rowLifeTotal");
        internal static readonly FieldInfo RowCount = AccessTools.Field(typeof(GUIStationRow), "txtPurchased"), RowCost = AccessTools.Field(typeof(GUIStationRow), "txtTotal");
        internal static readonly MethodInfo Update = AccessTools.Method(T, "UpdateFields"), Setup = AccessTools.Method(T, "SetupFields"),
            Total = AccessTools.Method(T, "GetTotal");
        private static readonly string[] Subtotals = { "rowFuelTotal", "rowLifeTotal", "rowPowerTotal", "rowDockTotal", "rowFinesTotal" };

        internal static GUIStationRow Row(GUIStationRefuel gui)
        {
            GUIStationRow row;
            return gui != null && Rows.TryGetValue(gui, out row) && row != null ? row : null;
        }

        internal static int FridgeRoom(GUIStationRefuel gui)
        {
            int[] room;
            return gui != null && Room.TryGetValue(gui, out room) ? room[0] : 0;
        }

        internal static int Bought(GUIStationRow row) { return Mathf.Max(0, Mathf.RoundToInt(row.fPurchased)); }

        /// <summary>The line's cost: whole meals, plus the boxes an order bigger than the fridge comes in.</summary>
        internal static float Cost(GUIStationRefuel gui, GUIStationRow row)
        {
            int bought = Bought(row);
            return bought * Plugin.MealPrice.Value + Order.Boxes(bought, FridgeRoom(gui)) * Plugin.BoxPrice.Value;
        }

        internal static float Sum(GUIStationRefuel gui)
        {
            float sum = 0f;
            foreach (string name in Subtotals)
            {
                FieldInfo f = AccessTools.Field(T, name);
                GUIStationRow r = f != null ? f.GetValue(gui) as GUIStationRow : null;
                if (r != null) sum += r.fTotal;
            }
            return sum;
        }
    }

    [HarmonyPatch(typeof(GUIStationRefuel), "Awake")]
    internal static class KioskBuilt
    {
        private static void Postfix(GUIStationRefuel __instance)
        {
            try
            {
                if (!Plugin.Enabled.Value || Kiosk.Row(__instance) != null) return;
                Transform list = Kiosk.List != null ? Kiosk.List.GetValue(__instance) as Transform : null;
                GUIStationRow after = Kiosk.After != null ? Kiosk.After.GetValue(__instance) as GUIStationRow : null;
                GameObject original = Resources.Load("GUIShip/GUIStationRow") as GameObject;
                if (list == null || original == null) return;
                GameObject made = UnityEngine.Object.Instantiate(original, list);
                made.name = "rowLarder";
                if (after != null) made.transform.SetSiblingIndex(after.transform.GetSiblingIndex() + 1);
                GUIStationRow row = made.GetComponent<GUIStationRow>();
                if (row != null) Kiosk.Rows.Add(__instance, row);
            }
            catch (Exception e) { Plugin.Once("Adding the provisions line failed", e); }
        }
    }

    [HarmonyPatch(typeof(GUIStationRefuel), "SetupFields")]
    internal static class KioskRow
    {
        // Cleared first: the kiosk works out fines as "everything owed less what it can account for",
        // and a stale figure on this line would be read as a fine.
        private static void Prefix(GUIStationRefuel __instance)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row != null) { row.fTotal = 0f; row.fPurchased = 0f; }
            }
            catch (Exception e) { Plugin.Once("Clearing the provisions line failed", e); }
        }

        private static void Postfix(GUIStationRefuel __instance, Ship objShip)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row == null) return;
                int aboard = 0, room = 0, most = 0;
                if (objShip != null && Plugin.Enabled.Value) Order.Measure(objShip, out aboard, out room, out most);
                int[] kept;
                if (Kiosk.Room.TryGetValue(__instance, out kept)) kept[0] = room; else Kiosk.Room.Add(__instance, new[] { room });
                Action refresh = Kiosk.Update == null ? (Action)null : () => Kiosk.Update.Invoke(__instance, null);
                row.Init(Order.Label(room), Plugin.MealPrice.Value, 5000f, 0f, aboard, aboard + most, 0f, refresh);
                if (refresh != null) refresh();
            }
            catch (Exception e) { Plugin.Once("Setting up the provisions line failed", e); }
        }
    }

    [HarmonyPatch(typeof(GUIStationRefuel), "UpdateFields")]
    internal static class KioskTotals
    {
        private static void Postfix(GUIStationRefuel __instance)
        {
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                if (row == null) return;
                // Meals come whole. The slider is continuous, so the order is rounded to the nearest
                // meal and the line shows that figure.
                int whole = Kiosk.Bought(row);
                row.fPurchased = whole;
                row.fTotal = whole > 0 ? Kiosk.Cost(__instance, row) : 0f;
                TMPro.TMP_Text count = Kiosk.RowCount != null ? Kiosk.RowCount.GetValue(row) as TMPro.TMP_Text : null;
                TMPro.TMP_Text cost = Kiosk.RowCost != null ? Kiosk.RowCost.GetValue(row) as TMPro.TMP_Text : null;
                if (count != null) count.text = whole.ToString();
                if (cost != null) cost.text = row.fTotal.ToString("#.00");
                if (row.fTotal == 0f) return;
                GUIStationRow life = Kiosk.LifeTotal != null ? Kiosk.LifeTotal.GetValue(__instance) as GUIStationRow : null;
                if (life != null) life.Init(1, life.strService, life.fTotal + row.fTotal);
                TMPro.TMP_Text grand = Kiosk.Grand != null ? Kiosk.Grand.GetValue(__instance) as TMPro.TMP_Text : null;
                if (grand != null) grand.text = Kiosk.Sum(__instance).ToString("#.00");
            }
            catch (Exception e) { Plugin.Once("Totalling the provisions line failed", e); }
        }
    }

    [HarmonyPatch(typeof(GUIStationRefuel), "GetTotal")]
    internal static class KioskOwed
    {
        private static void Postfix(GUIStationRefuel __instance, ref float __result)
        {
            GUIStationRow row = Kiosk.Row(__instance);
            if (row != null && row.fPurchased > 0f) __result += Kiosk.Cost(__instance, row);
        }
    }

    [HarmonyPatch(typeof(GUIStationRefuel), "OnSubmit")]
    internal static class KioskPaid
    {
        internal struct Bill { public Ship Ship; public int Meals; public float Cost; public double Funds; public CondOwner Payer; public string Station; }

        private static void Prefix(GUIStationRefuel __instance, out Bill __state)
        {
            __state = new Bill();
            try
            {
                GUIStationRow row = Kiosk.Row(__instance);
                Ship ship = Kiosk.ShipField != null ? Kiosk.ShipField.GetValue(__instance) as Ship : null;
                if (row == null || ship == null || Kiosk.Bought(row) <= 0 || __instance.COSelf == null || __instance.COSelf.ship == null) return;
                Interaction current = __instance.COSelf.GetInteractionCurrent();
                CondOwner payer = current != null ? current.objThem : null;
                if (payer == null || Kiosk.Total == null) return;
                string port = __instance.COSelf.ship.strRegID + DataHandler.GetString("GUI_REFUEL_PORT_SUFFIX");
                double funds = payer.GetCondAmount("StatUSD");
                float owed = (float)Kiosk.Total.Invoke(__instance, new object[] { port, payer.strID, ship.strRegID });
                if (owed > funds) return;       // the kiosk will refuse the whole order; leave the line showing
                float cost = Kiosk.Cost(__instance, row);
                __state = new Bill { Ship = ship, Meals = Kiosk.Bought(row), Cost = cost, Payer = payer, Funds = funds, Station = __instance.COSelf.ship.strRegID };
                Ledger.AddLI(new LedgerLI(port, payer.strID, cost, "Provisions", ship.strRegID));
                row.fTotal = 0f;
                row.fPurchased = 0f;
            }
            catch (Exception e) { Plugin.Once("Billing the provisions failed", e); }
        }

        private static void Postfix(GUIStationRefuel __instance, Bill __state)
        {
            try
            {
                if (__state.Ship == null || __state.Meals <= 0) return;
                bool paid = __state.Cost < 0.005f || (__state.Payer != null && __state.Payer.GetCondAmount("StatUSD") < __state.Funds - 0.001);
                if (!paid) return;
                int boxed, chilled;
                int put = Order.Deliver(__state.Ship, __state.Station, __state.Meals, out chilled, out boxed);
                Plugin.Log.LogInfo("Delivered " + put + " of " + __state.Meals + " meals bought at " + __state.Station + " (" + Stock.Menu(__state.Station).Count + " dishes on its menu) for " + __state.Ship.strRegID + ": " + chilled + " into the fridge, " + (put - chilled) + " in " + boxed + " box(es) in the loading area.");
                if (__state.Payer != null)
                    __state.Payer.LogMessage("Provisions aboard: " + chilled + " in the fridge" + (boxed > 0 ? ", " + (put - chilled) + " more in " + boxed + (boxed == 1 ? " box" : " boxes") + " in the trade zone." : "."), "Neutral", __state.Payer.strID);
                if (Kiosk.Setup != null) Kiosk.Setup.Invoke(__instance, new object[] { __state.Ship });
            }
            catch (Exception e) { Plugin.Once("Delivering provisions failed", e); }
        }
    }
}
