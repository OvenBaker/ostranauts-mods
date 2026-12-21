using System;
using System.Reflection;
using System.Runtime.Serialization;

// 11. Suit scrubbers (Ad Aspera 0.12.11). Alone: orbit-tests.sh scrubber
//     11.1 The game's fault: GasPump.Respire2's last resort for where a suit's scrubber puts what it takes is the suit's own
//          contents, through CondOwner.GetCOsEarlyOut, whose visitor (CondOwnerVisitorEarlyOut) keeps the first item it meets
//          and never hands it on, so the list it returns holds only a null. Run on the game's own classes. If this fails, the
//          game has mended it: its scrubber would then fall back on the suit's O2 bottle, so keep SuitScrubber and recheck the
//          root README's row.
//     11.2 The mod's sum is the game's (Respire2's line, copied below), to the bit, and with the helmet's 0.125 m3 it takes
//          all of the helmet's CO2 in a second.
//     11.3 What counts as a suit scrubber: HelmetCO2 and HelmetCO2Contam as the game's data has them, and nothing else the
//          game respires or pumps with (breathing, room scrubbers, a pressure suit's vent, the oxygen feed).
internal static class ScrubberTests
{
    private const double R = 0.008314000442624092;

    internal static void Run(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Type patch = mod.GetType("AdAspera.SuitScrubberPatch", true);
        var moles = (Func<float, double, float, float, float, double, double, double>)Delegate.CreateDelegate(
            typeof(Func<float, double, float, float, float, double, double, double>), patch.GetMethod("Moles", any));
        var isScrubber = (Func<JsonGasRespire, bool>)Delegate.CreateDelegate(typeof(Func<JsonGasRespire, bool>), patch.GetMethod("IsSuitScrubber", any));

        Console.WriteLine("Suit scrubbers: the game's search of a suit's own contents, the scrubber's sum, and which respires count.");

        // 11.1
        var ct = (CondTrigger)FormatterServices.GetUninitializedObject(typeof(CondTrigger));
        var bottle = (CondOwner)FormatterServices.GetUninitializedObject(typeof(CondOwner));
        var inner = new CondOwnerVisitorEarlyOut();
        CondOwnerVisitor wrapper = CondOwnerVisitorEarlyOut.WrapVisitor(inner, ct);
        wrapper.Visit(bottle);
        bool lost = (object)inner.CO == null;
        check(lost, "the game's GetCOsEarlyOut now hands on what it finds: a suit's scrubber would fall back on its O2 bottle (keep SuitScrubber; recheck the root README row)");
        Console.WriteLine("11.1 GetCOsEarlyOut with a trigger: the visitor keeps " + ((wrapper as CondOwnerVisitorEarlyOut) != null && (object)((CondOwnerVisitorEarlyOut)wrapper).CO == bottle ? "the item" : "nothing")
            + " and hands on " + (lost ? "nothing (the game's fault is still there)" : "the item"));

        // 11.2
        int differ = 0;
        var rnd = new Random(11);
        for (int k = 0; k < 2000; k++)
        {
            float conv = k % 2 == 0 ? 1f : (float)rnd.NextDouble();
            double pp = rnd.NextDouble() * 5.0;
            float vol = k % 3 == 0 ? 0.125f : (float)(rnd.NextDouble() * 0.2);
            float coeff = (float)(0.5 + rnd.NextDouble() * 3.0);
            float turbo = k % 5 == 0 ? 2f : 1f;
            double temp = 200.0 + rnd.NextDouble() * 150.0;
            double have = rnd.NextDouble() * 0.2;
            // GasPump.Respire2, 1.1.0.4 to 1.1.0.13: num3 = fConvRate * condAmount * (gr.fVol * fCoeff * num2) / (0.008314 * num5), capped at what is there.
            double game = (double)conv * pp * (double)(vol * coeff * turbo) / (0.008314000442624092 * temp);
            if (game > have) game = have;
            if (double.IsNaN(game)) game = 0.0;
            if (BitConverter.DoubleToInt64Bits(game) != BitConverter.DoubleToInt64Bits(moles(conv, pp, vol, coeff, turbo, temp, have))) differ++;
        }
        check(differ == 0, "the suit scrubber's sum differs from the game's in " + differ + " of 2000 cases");
        double helmet = 1.19 * 0.125 / (R * 300.0);     // the helmet's CO2 at 1.19 kPa, 300 K: about 0.06 mol
        double taken = moles(1f, 1.19, 0.125f, 1f, 1f, 300.0, helmet);
        check(taken == helmet, "a working suit scrubber should take all of the helmet's CO2 in a second, took " + taken + " of " + helmet);
        Console.WriteLine("11.2 Sum: the game's in all 2000 cases; at 1.19 kPa in the 0.125 m3 helmet it takes " + taken.ToString("0.0000") + " of " + helmet.ToString("0.0000") + " mol in a second.");

        // 11.3 As in the game's gasrespires (1.1.0.4 to 1.1.0.13).
        Func<string, string, string, string, string, string[], JsonGasRespire> make = (name, cta, ctb, sigB, charge, gases) =>
        {
            var gr = new JsonGasRespire { strName = name, strCTA = cta, strCTB = ctb, strSignalCTB = sigB, strChargeProfileUse = charge, fVol = 0.125f };
            if (gases != null)
            {
                gr.aGases = new JsonGasRespireData[gases.Length];
                for (int i = 0; i < gases.Length; i++)
                {
                    string[] io = gases[i].Split('>');
                    gr.aGases[i] = new JsonGasRespireData { strName = name + i, strGasIn = io[0], strGasOut = io[1], fConvRate = 1f, fGasPressTotalRef = 101.3f, fStatRate = -5f };
                }
            }
            return gr;
        };
        string[] filter = { "CO>CO", "CO2>CO2", "H2SO4>H2SO4", "NH3>NH3", "Smoke>Smoke" };
        check(isScrubber(make("HelmetCO2", "TIsAirtightHumanDeadOrAlive", "TIsAirtightNoHuman", null, null, new[] { "CO2>CO2" })), "HelmetCO2 should count as a suit scrubber");
        check(isScrubber(make("HelmetCO2Contam", "TIsAirtightHumanDeadOrAlive", "TIsAirtightNoHuman", null, null, filter)), "HelmetCO2Contam should count as a suit scrubber");
        check(!isScrubber(make("HumanO2", "TIsAirtightHumanOrRoom", "TIsAirtightHumanOrRoom", null, null, new[] { "O2>CO2", "CO>CO", "CO2>CO2" })), "breathing is not a suit scrubber");
        check(!isScrubber(make("AtmoScrubber01", "TIsAirtightNoHuman", "TIsAirtightNoHuman", null, null, new[] { "CO2>CO2" })), "a room scrubber is not a suit scrubber");
        check(!isScrubber(make("HelmetVent", "TIsAirtightHumanDeadOrAlive", "TIsAirtightNoHuman", null, "HelmetVent", null)), "a pressure suit's vent is not a suit scrubber");
        check(!isScrubber(make("HelmetO2", "TIsFitContainerEVABottle", "TIsAirtightHuman", "TIsO2PPLow", null, null)), "the oxygen feed is not a suit scrubber");
        check(!isScrubber(make("Odd", "TIsAirtightHumanDeadOrAlive", "TIsAirtightNoHuman", null, null, new[] { "CO2>O2" })), "a respire that turns one gas into another is not a filter");
        Console.WriteLine("11.3 HelmetCO2 and HelmetCO2Contam count as suit scrubbers; breathing, room scrubbers, the vent and the oxygen feed do not.");
        Console.WriteLine("     With the scrubber stopped, the helmet gains the wearer's breath: at most 0.045 x ppO2 x 0.001 / 0.125 kPa a second (HumanO2), "
            + (0.045 * 20.0 * 0.001 / 0.125 * 41.0).ToString("0.00") + " kPa in 41 s at 20 kPa O2.");
    }
}
