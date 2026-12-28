// How much of a row on the item info panel a text takes up. Used by RowTextTests and by the checks that run the parts. Not part of the mod DLL.
using System;

/// <summary>
/// A row on the panel (NumbElement in NumbModule), by the game's own prefab and scene in 1.1.0.13, in the units of its 1280x720 canvas:
/// the panel is 256 wide (Canvas Crew Bar/pnlMegaTooltip in the play scene, level2; the copy in resources.assets is 346 wide and not the
/// one used), less 7 for the module's margins and 5.12 for the scroll bar a long list has. The label and its colon stand at the left in a box with 5 on
/// each side; the value ends 5 from the right edge and grows to the left. Neither is wrapped, shrunk or cut. Both are Roboto-Regular SDF, size 12, bold:
/// the font has no bold of its own, so each character is 0.84 (its boldSpacing, 7 hundredths of 12) wider. It has no kerning.
/// </summary>
internal static class RowBox
{
    internal const double Row = 256.0 - 7.0 - 5.12, Size = 12.0, Bold = 0.84;
    /// <summary>Left clear between the label and the longest value.</summary>
    internal const double Gap = 5.0;

    /// <summary>Roboto Regular's advance widths, space to tilde, in 2048ths of its size, as in that font asset.</summary>
    private static readonly int[] Widths =
    {
            507, 528, 656, 1261, 1150, 1499, 1273, 358, 700, 712, 882, 1161, 402, 565, 538, 843, 1150, 1150, 1150,
            1150, 1150, 1150, 1150, 1150, 1150, 1150, 496, 433, 1042, 1124, 1070, 968, 1839, 1336, 1275, 1333, 1343, 1164,
            1133, 1396, 1461, 558, 1129, 1284, 1101, 1788, 1461, 1408, 1292, 1408, 1261, 1215, 1222, 1327, 1303, 1817, 1284,
            1229, 1226, 544, 840, 544, 856, 924, 633, 1113, 1148, 1071, 1156, 1085, 712, 1148, 1127, 496, 489, 1038,
            496, 1796, 1129, 1168, 1148, 1164, 693, 1056, 670, 1129, 992, 1540, 1015, 970, 1015, 693, 500, 693, 1392
    };

    internal static double Width(string text)
    {
        double all = 0.0;
        foreach (char c in text)
        {
            if (c < ' ' || c > '~') throw new ArgumentException("no width known for '" + c + "' in \"" + text + "\"");
            all += Widths[c - ' '] * Size / 2048.0 + Bold;
        }
        return all;
    }

    /// <summary>What there is for a value beside this label.</summary>
    internal static double Room(string label) { return Row - (Width(label + ":") + 10.0) - 5.0; }

    internal static bool Fits(string label, string value) { return Width(value) + Gap <= Room(label); }
}
