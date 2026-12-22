// For other mods: what is on the panel in view of the nav console being used, and whether that has changed.
using Ostranauts.ShipGUIs.NavStation;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// What another mod needs to know of a nav console with more than one panel. It answers for a stock console too, which
    /// has one. A module's name is its panel's ("NavModMap"); a damaged chip's ends in Dmg ("NavModMapDmg").
    /// </summary>
    public static class NavPanels
    {
        /// <summary>
        /// Goes up whenever what is on view may have changed: a step to another panel, modules rearranged, a panel named,
        /// another console opened or switched to. Compare it with the last one seen; it is cheap to read every frame.
        /// </summary>
        public static int Changes { get; internal set; }

        /// <summary>That module is mounted on the panel in view of the open console. False with no console open, and in the PDA's nav screen.</summary>
        public static bool InView(string module)
        {
            GUIOrbitDraw gui = Open;
            Transform t = gui == null || string.IsNullOrEmpty(module) ? null : gui.transform.Find(module);
            return t != null && t.gameObject.activeSelf && t.GetComponent<NavModBase>() != null;
        }

        /// <summary>The panel in view, from 1; 0 with no console open.</summary>
        public static int Panel
        {
            get
            {
                GUIOrbitDraw gui = Open;
                if (gui == null) return 0;
                ConsoleKind kind = ConsoleParts.KindOf(gui.COSelfBase());
                return kind == null ? 1 : Consoles.View;
            }
        }

        /// <summary>How many panels the open console has; 0 with none open.</summary>
        public static int Count
        {
            get
            {
                GUIOrbitDraw gui = Open;
                if (gui == null) return 0;
                ConsoleKind kind = ConsoleParts.KindOf(gui.COSelfBase());
                return kind == null ? 1 : kind.Panels;
            }
        }

        /// <summary>What a panel of the open console is called; null when it has no such panel, or none is open.</summary>
        public static string Name(int panel)
        {
            if (panel < 1 || panel > Count) return null;
            GUIOrbitDraw gui = Open;
            return ConsoleParts.KindOf(gui.COSelfBase()) == null ? gui.strFriendlyName : Consoles.Name(gui.COSelfBase(), panel);
        }

        private static GUIOrbitDraw Open
        {
            get
            {
                GUIOrbitDraw gui = GUIOrbitDraw.Instance;
                return gui == null || gui.IsPDANav || gui.COSelfBase() == null ? null : gui;
            }
        }
    }
}
