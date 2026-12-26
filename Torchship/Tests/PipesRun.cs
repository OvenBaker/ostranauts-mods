// The pipes between heaters on a ship: what each heater is told to look like when one comes, goes, is switched, broken or turned.
// Stood in for: the engine's own pictures and materials (Item.SetAlt, and the making of a picture, whose pixels are tested in
// Torch/Tests/PipeTests.cs). Part of PeroxideRun, on its deck.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

internal static partial class PeroxideRun
{
    private static readonly Dictionary<CondOwner, Item> Items = new Dictionary<CondOwner, Item>();
    private static readonly List<string> Drawn = new List<string>(), Painted = new List<string>();
    private static bool blank;          // no picture can be made

    private static class PipeStubs
    {
        internal static void ItemOf(CondOwner __instance, ref Item __result) { Items.TryGetValue(__instance, out __result); }
        internal static bool Alt(Item __instance, string strImg, string strImgNorm, string strImgDamaged)
        {
            WatchTests.Set(__instance, "strImgOverride", strImg);
            Drawn.Add(strImg + " " + strImgNorm + " " + strImgDamaged);
            return false;
        }
        internal static bool Paint(string asked)
        {
            if (blank || DataHandler.dictImages.ContainsKey(asked)) return false;
            Painted.Add(asked);
            DataHandler.dictImages[asked] = WatchTests.Alive<Texture2D>();
            return false;
        }
    }

    private static CondOwner Heats(string kind, double left, double up, int quarter = 0)
    {
        JsonItemDef d = DataHandler.dictItemDefs[DataHandler.dictCOs["ItmTs" + kind].strItemDef];
        double x = left + (d.nCols - 1) / 2.0;
        CondOwner co = quarter % 2 == 0 ? Part("ItmTs" + kind, x, up, quarter) : Part("ItmTs" + kind, left, up + (d.nCols - 1) / 2.0, quarter);
        Item it = WatchTests.Alive<Item>();
        it.jid = d;
        WatchTests.Set(it, "strImgOverride", d.strImg); WatchTests.Set(it, "fRotLast", 90f * quarter);
        Items[co] = it;
        Count(co, true);
        return co;
    }

    private static void Piped()
    {
        Console.WriteLine("The pipes between heaters, as a ship's heaters come and go");
        Action look = (Action)Delegate.CreateDelegate(typeof(Action), torch.GetType("Torchship.HeaterPipes", true).GetMethod("Tick", Any));
        Func<CondOwner, string> shows = co => Items[co].ImgOverride.Substring("ItmTsHeater".Length);
        Harmony stand = new Harmony("test.pipes");
        stand.Patch(AccessTools.PropertyGetter(typeof(CondOwner), "Item"), null, new HarmonyMethod(typeof(PipeStubs).GetMethod("ItemOf", Any)));
        stand.Patch(typeof(Item).GetMethods(Any).Single(m => m.Name == "SetAlt" && m.GetParameters().Length > 1), new HarmonyMethod(typeof(PipeStubs).GetMethod("Alt", Any)));
        stand.Patch(torch.GetType("Torchship.Equipment", true).GetMethod("Picture", Any), new HarmonyMethod(typeof(PipeStubs).GetMethod("Paint", Any)));
        Dictionary<string, Texture2D> kept = DataHandler.dictImages;
        DataHandler.dictImages = new Dictionary<string, Texture2D>();
        try
        {
            Sea(8000.0);
            CondOwner barrel = Heats("HeaterBarrel", 40, 40), kiln = Heats("HeaterKiln", 41, 40), far = Heats("HeaterModule", 44, 40), side = Heats("HeaterModule", 40, 44, 1);
            bool waits = Drawn.Count == 0;
            look();
            Check("a barrel with a kiln on its right, a ship just loaded: joined at the first look, colours, light and wear alike; one a tile away and one a quarter turn off are left alone", waits
                && Drawn.OrderBy(d => d, StringComparer.Ordinal).SequenceEqual(new[] { "ItmTsHeaterBarrel~r.a01-ov ItmTsHeaterBarreln~r.a01-ov ItmTsHeaterBarrelDmg~r.a01-ov", "ItmTsHeaterKiln~.a01o--.- ItmTsHeaterKilnn~.a01o--.- ItmTsHeaterKilnDmg~.a01o--.-" }), string.Join("; ", Drawn.ToArray()));
            int drawn = Drawn.Count, painted = Painted.Count;
            for (int i = 0; i < 100; i++) look();
            Check("  and a hundred frames with nothing changed do nothing", Drawn.Count == drawn && painted == 6);
            Count(barrel, false); CondOwner off = Heats("HeaterBarrelOff", 40, 40);
            Check("the barrel switched off is drawn with its pipes at once, before the next frame", shows(off) == "BarrelOff~r.a01-ov");
            look();
            Count(off, false); CondOwner broken = Heats("HeaterBarrelDmg", 40, 40);
            Check("  and broken", shows(broken) == "BarrelDmg~r.a01-ov" && Drawn[Drawn.Count - 1].EndsWith("~r.a01-ov " + (DataHandler.dictItemDefs[DataHandler.dictCOs["ItmTsHeaterBarrelDmg"].strItemDef].strImgDamaged ?? "")));
            look(); painted = Painted.Count;
            Count(kiln, false); look();
            Check("the kiln taken out: the barrel has its own picture again", shows(broken) == "BarrelDmg");
            CondOwner back = Heats("HeaterKiln", 41, 40); look();
            Check("  and put back: the pictures made before are used, none is made twice", shows(broken) == "BarrelDmg~r.a01-ov" && shows(back) == "Kiln~.a01o--.-" && Painted.Count == painted && Painted.Distinct().Count() == Painted.Count);
            Count(back, false); CondOwner about = Heats("HeaterKiln", 41, 43, 2); look();
            CondOwner under = Heats("HeaterKiln", 41, 40); look();
            Check("two kilns head to head are joined, with the barrel beside the lower one", shows(about) == "Kiln~.b10s--.b01bs-" && shows(under) == "Kiln~.a01bs-.a10s--" && shows(broken) == "BarrelDmg~r.a01-bh", shows(about) + " " + shows(under) + " " + shows(broken));
            Ship first = ship;
            Sea(8000.0);
            CondOwner other = Heats("HeaterBarrel", 43, 40); look();
            Check("one on another ship, on the next tile, is not joined to them", shows(other) == "Barrel" && ship != first);
            blank = aside = true; Told.Clear();
            CondOwner next = Heats("HeaterCompressore", 44, 40);
            look(); look(); Count(next, false); Heats("HeaterCompressore", 44, 40); look();
            Check("if a picture cannot be made, they are all drawn as if alone, and the log says so once", shows(other) == "Barrel" && shows(next) == "Compressore" && Told.Count == 1 && Told[0].Contains("as if each stood alone"), string.Join("; ", Told.ToArray()));
        }
        finally { stand.UnpatchSelf(); DataHandler.dictImages = kept; Items.Clear(); blank = aside = false; }
    }
}
