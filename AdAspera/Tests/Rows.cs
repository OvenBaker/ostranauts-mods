using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

// The rows of a long table, so that several processes can share the flying. A section with a long table asks for all its
// rows at once (Rows.All) and only then prints and checks them. Run plainly, the rows are flown there and then. As share
// k of n, the process flies its own rows, writes their figures to a file and stops there, having printed and checked
// nothing. Collecting, the section reads every row back and prints and checks the whole table, so sums and worst cases
// are over all of it and each check is made once, just as when it was all flown in one go. Figures are written as the
// bits of the doubles, so nothing is rounded on the way.
internal static class Rows
{
    /// <summary>Thrown when a share has flown its rows and written them: the rest of the section is not its work.</summary>
    internal sealed class Done : Exception { }

    private static string section, folder;
    private static int share, shares;           // share 0: none (fly them all, or collect)
    private static bool collect, used;

    /// <summary>True while this process only flies a share of the rows: it must print and check nothing.</summary>
    internal static bool Flying { get { return share > 0; } }

    /// <summary>This process flies share k of n of the section's rows and leaves them in the folder.</summary>
    internal static void Fly(string name, int k, int n, string into) { section = name; share = k; shares = n; folder = into; }

    /// <summary>This process takes the section's rows from the folder.</summary>
    internal static void Collect(string name, string from) { section = name; collect = true; folder = from; }

    /// <summary>A share that flew nothing, or rows nobody asked for, means the section and its table do not belong together.</summary>
    internal static void Finished()
    {
        if ((share > 0 || collect) && !used) throw new InvalidOperationException("section " + section + " has no shared rows");
    }

    /// <summary>
    /// Every row's results, in order. The cost is a rough length of each row (any unit), used only to share the rows
    /// out evenly: longest first, each to the share with the least so far. Every process works out the same shares.
    /// </summary>
    internal static T[][] All<T>(int count, Func<int, double> cost, Func<int, T[]> fly) where T : class
    {
        if ((share > 0 || collect) && used) throw new InvalidOperationException("section " + section + " has a second table of shared rows");
        used = true;
        double[][] rows = collect ? Read(count) : new double[count][];
        if (!collect)
        {
            int[] owner = Owners(count, cost);
            for (int i = 0; i < count; i++) if (share == 0 || owner[i] == share) rows[i] = Pack(fly(i));
        }
        if (share > 0) { Write(rows); throw new Done(); }
        return rows.Select(Unpack<T>).ToArray();
    }

    private static int[] Owners(int count, Func<int, double> cost)
    {
        var owner = new int[count];
        if (share == 0) return owner;
        var load = new double[shares];
        foreach (int i in Enumerable.Range(0, count).OrderByDescending(cost).ThenBy(i => i))
        {
            int least = Array.IndexOf(load, load.Min());
            load[least] += cost(i);
            owner[i] = least + 1;
        }
        return owner;
    }

    // A result's public fields (numbers and yes/no), in the order they are declared.
    private static FieldInfo[] Fields(Type t) { return t.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.MetadataToken).ToArray(); }

    private static double[] Pack<T>(T[] results)
    {
        FieldInfo[] fields = Fields(typeof(T));
        return results.SelectMany(r => fields.Select(f =>
        {
            object v = f.GetValue(r);
            if (v is double) return (double)v;
            if (v is bool) return (bool)v ? 1.0 : 0.0;
            if (v is int) return (double)(int)v;
            if (v is long) return (double)(long)v;
            throw new InvalidOperationException(typeof(T).Name + "." + f.Name + " cannot be shared");
        })).ToArray();
    }

    private static T[] Unpack<T>(double[] row)
    {
        FieldInfo[] fields = Fields(typeof(T));
        if (row.Length % fields.Length != 0) throw new InvalidDataException("a row of " + typeof(T).Name + " has " + row.Length + " figures");
        var results = new T[row.Length / fields.Length];
        for (int i = 0; i < results.Length; i++)
        {
            results[i] = (T)Activator.CreateInstance(typeof(T), true);
            for (int k = 0; k < fields.Length; k++)
            {
                double v = row[i * fields.Length + k];
                Type t = fields[k].FieldType;
                fields[k].SetValue(results[i], t == typeof(bool) ? v != 0.0 : t == typeof(int) ? (int)v : t == typeof(long) ? (long)v : (object)v);
            }
        }
        return results;
    }

    private static void Write(double[][] rows)
    {
        var lines = new List<string>();
        for (int i = 0; i < rows.Length; i++)
            if (rows[i] != null) lines.Add(i + " " + string.Join(" ", rows[i].Select(v => BitConverter.DoubleToInt64Bits(v).ToString("X16"))));
        File.WriteAllLines(Path.Combine(folder, section + "." + share + ".rows"), lines);
        Console.WriteLine(lines.Count + " of " + rows.Length + " rows flown.");
    }

    private static double[][] Read(int count)
    {
        var rows = new double[count][];
        foreach (string file in Directory.GetFiles(folder, section + ".*.rows"))
            foreach (string line in File.ReadAllLines(file))
            {
                string[] p = line.Split(' ');
                int i = int.Parse(p[0], CultureInfo.InvariantCulture);
                if (i < 0 || i >= count || rows[i] != null) throw new InvalidDataException("section " + section + ": row " + i + " of " + count + " is there twice, or should not be");
                rows[i] = p.Skip(1).Select(x => BitConverter.Int64BitsToDouble(long.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture))).ToArray();
            }
        for (int i = 0; i < count; i++) if (rows[i] == null) throw new InvalidDataException("section " + section + ": row " + i + " of " + count + " was not flown");
        return rows;
    }
}
