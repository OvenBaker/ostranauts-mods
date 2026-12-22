using System;
using System.Collections;
using System.Linq;
using System.Reflection;

// 13. The refuel kiosk's gas rows (Ad Aspera 0.13.0). Alone: orbit-tests.sh kiosk
//     13.1 The patch on the game's own GUIStationRefuel.OnSubmit, read from its code: the three gas loops ask the mod what a
//          vessel takes, and the fuel, reactor lining and battery loops are left alone.
//     13.2 The game's gas loop, copied below, with the game's minimum and with the mod's: no tank holds less afterwards, and
//          every kilogram bought goes in while there is room for it.
//     13.3 The settling of the vessels that were given gas: none is left holding less than before, or over its rating by the fill.
internal static class KioskTests
{
    internal static void Run(Assembly mod, Action<bool, string> check)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        Console.WriteLine("Refuel kiosk: what Accept does to the gas already aboard.");
        Type model = mod.GetType("AdAspera.StationModel", true);
        var takes = (Func<float, float, float>)Delegate.CreateDelegate(typeof(Func<float, float, float>), model.GetMethod("Takes", any));

        // 13.1
        MethodBase submit = typeof(GUIStationRefuel).GetMethod("OnSubmit", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        Type processor = Assembly.LoadFrom(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(mod.Location), "0Harmony.dll")).GetType("HarmonyLib.PatchProcessor", true);
        MethodInfo read = processor.GetMethods(any).First(m => m.Name == "GetOriginalInstructions" && m.GetParameters().Length == 2 && !m.GetParameters()[1].ParameterType.IsByRef);
        object code = read.Invoke(null, new object[] { submit, null });
        Func<object, string> calls = i => { MethodInfo m = i.GetType().GetField("operand").GetValue(i) as MethodInfo; return m == null ? null : m.DeclaringType.Name + "." + m.Name; };
        Func<object, string> row = list => string.Join(" ", ((IEnumerable)list).Cast<object>().Select(calls).Where(c => c == "Mathf.Min" || c == "StationModel.Takes" || c == "GasContainer.AddGasMols" || c == "CondOwner.AddCondAmount").ToArray());
        string before = row(code);
        string after = row(mod.GetType("AdAspera.StationRefuelPatch", true).GetMethod("Transpiler", any).Invoke(null, new[] { code }));
        int gas = (after + " ").Split(new[] { "StationModel.Takes GasContainer.AddGasMols " }, StringSplitOptions.None).Length - 1;
        int left = after.Split(' ').Count(c => c == "Mathf.Min"), were = before.Split(' ').Count(c => c == "Mathf.Min");
        check(gas == 3 && were == 7 && left == 4, "the kiosk's three gas loops (thrusters, O2, N2) should use the mod's sum and the other four the game's: " + after);
        check(after.Replace("StationModel.Takes", "Mathf.Min") == before, "nothing else in the kiosk's Accept should change");
        Console.WriteLine("13.1 the game's Accept: " + gas + " gas loops of 3 changed, " + left + " other rows left as they are");

        // 13.2
        Func<float, float, float> game = Math.Min;
        double[] cold = { 610.0, 100.0 };
        double[] stock = Fill(game, 0f, new[] { 375f, 375f }, cold);
        check(stock[0] < 376 && stock[1] > 334, "the game no longer takes gas out of a tank over its rating with nothing bought: this patch can go");
        double[] ours = Fill(takes, 0f, new[] { 375f, 375f }, cold);
        check(ours[0] == 610 && ours[1] == 100, "nothing bought should change nothing");
        Console.WriteLine("13.2 610 kg in a tank that takes 375, beside one with 100, nothing bought: the game leaves " + stock[0].ToString("0") + " and " + stock[1].ToString("0") + " kg, the mod " + ours[0].ToString("0") + " and " + ours[1].ToString("0"));
        var rnd = new Random(12);
        int less = 0, wrong = 0, same = 0, plain = 0;
        for (int k = 0; k < 50000; k++)
        {
            int n = 1 + rnd.Next(5);
            float[] cap = new float[n]; double[] had = new double[n];
            bool over = false;
            for (int i = 0; i < n; i++) { cap[i] = (float)(5 + 2000 * rnd.NextDouble()); had[i] = cap[i] * (rnd.Next(3) == 0 ? 1.0 + rnd.NextDouble() : rnd.NextDouble()); over |= (float)had[i] > cap[i]; }
            double room = had.Select((h, i) => Math.Max(0.0, cap[i] - h)).Sum();
            float buy = rnd.Next(4) == 0 ? 0f : rnd.Next(4) == 0 ? 0.00001f : (float)(room * 1.1 * rnd.NextDouble());
            double[] now = Fill(takes, buy, cap, had);
            for (int i = 0; i < n; i++) if (now[i] < had[i]) less++;
            if (Math.Abs(now.Sum() - had.Sum() - Math.Min(buy, room)) > 0.01) wrong++;
            if (!over) { plain++; if (now.SequenceEqual(Fill(game, buy, cap, had))) same++; }
        }
        check(less == 0, less + " tanks held less after Accept than before");
        check(wrong == 0, "in " + wrong + " fills the tanks did not get what was bought");
        check(same == plain && plain > 1000, "with no tank over its rating the fill should be the game's, to the last bit: " + same + " of " + plain);
        Console.WriteLine("     50,000 rows of one to five tanks: none left with less, all that was bought delivered; " + plain + " with no tank over its rating filled just as the game does");

        // 13.3
        MethodInfo settle = model.GetMethod("Settle", any);
        Func<double, double, double, double, double, bool, double[]> settled = (was, now, temp, reference, full, chilled) =>
        {
            object[] a = { was, now, temp, reference, full, chilled, 0.0, 0.0 };
            settle.Invoke(null, a);
            return new[] { (double)a[6], (double)a[7] };
        };
        const double R = 0.008314;
        int lost = 0, high = 0, unlike = 0;
        for (int k = 0; k < 50000; k++)
        {
            double full = 41400.0 * (0.5 + 5 * rnd.NextDouble()) / R, temp = 100 + 300 * rnd.NextDouble(), reference = 293 + 30 * rnd.NextDouble();
            double was = full / temp * 1.3 * rnd.NextDouble(), now = Math.Max(was, full / temp * rnd.NextDouble()) + 1.0;
            bool chilled = rnd.Next(3) == 0;
            double[] r = settled(was, now, temp, reference, full, chilled);
            if (now * r[1] < was * (1 - 1e-12)) lost++;
            if (now * r[1] > Math.Max(was, full / r[0]) * (1 + 1e-12) || (!chilled && r[0] > temp && now * r[1] * r[0] > full * (1 + 1e-9))) high++;
            // What it held fits at the room's temperature: as Ad Aspera has settled every fill since 0.12.
            if (was <= full / Math.Max(temp, reference))
            {
                double at = temp < reference && !chilled ? reference : temp;
                if (r[0] != at || Math.Abs(r[1] - Math.Min(1.0, full / at / now)) > 1e-12) unlike++;
            }
        }
        check(lost == 0 && high == 0, lost + " settled with less than they held, " + high + " filled or warmed past their rating");
        check(unlike == 0, unlike + " that need no exception settled otherwise than before");
        Console.WriteLine("13.3 50,000 fills settled: none left with less than it held, none filled or warmed past its rating");
    }

    /// <summary>GUIStationRefuel.OnSubmit's gas loop, 1.1.0.4 to 1.1.0.13, in kilograms.</summary>
    private static double[] Fill(Func<float, float, float> min, float purchased, float[] cap, double[] aboard)
    {
        double[] now = (double[])aboard.Clone();
        float num = purchased;
        for (int i = 0; i < cap.Length; i++)
        {
            float total = min(cap[i] - (float)now[i], num);
            now[i] += total;
            num -= total;
            if (num <= 0f) break;
        }
        return now;
    }
}
