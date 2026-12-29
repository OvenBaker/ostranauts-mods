using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using LitJson;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// The pictures a ship broker shows of our refits. The game looks for a ship's pictures in images/ships/ and its name: one
    /// of the whole ship, under the ship's name, and one of each room of a kind. The refits have no such folder, so they
    /// were shown as an outline. Ours are drawn by tools/refit-pictures.py and built into the DLL: the whole ship, and each room the refit
    /// changes. Its other rooms get the base ship's own pictures, from the player's game folder. A folder of the refit's
    /// name in any mod's images/ships goes before ours, whole.
    /// The pictures are kept where the game keeps its own (DataHandler.dictImages) and, like those, never destroyed: the
    /// game's screens show them and let go of them, and the base's are shown with the base ship too.
    /// </summary>
    internal static class RefitPictures
    {
        internal const string Resource = "RefitPictures.json", Folder = "ships/";

        /// <summary>One picture of a refit: what the game calls it, and our file, or the base ship's name for it.</summary>
        internal struct Shot
        {
            internal string As, Ours, Base;
        }

        internal sealed class Set
        {
            internal string Name, Base;
            internal readonly List<Shot> Shots = new List<Shot>();
        }

        private static Dictionary<string, Set> sets;
        private static readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        internal static Dictionary<string, Set> Sets
        {
            get
            {
                if (sets != null) return sets;
                sets = new Dictionary<string, Set>(StringComparer.Ordinal);     // first, so that a list that cannot be read is tried once
                byte[] data = Equipment.Art(Resource);
                if (data != null) sets = Read(Encoding.UTF8.GetString(data));
                return sets;
            }
        }

        internal static Dictionary<string, Set> Read(string json)
        {
            Dictionary<string, Set> all = new Dictionary<string, Set>(StringComparer.Ordinal);
            JsonData list = JsonMapper.ToObject(json)["refits"];
            for (int i = 0; i < list.Count; i++)
            {
                Set s = new Set { Name = (string)list[i]["name"], Base = (string)list[i]["base"] };
                JsonData shots = list[i]["pictures"];
                for (int j = 0; j < shots.Count; j++)
                {
                    bool ours = shots[j].Keys.Contains("ours");
                    s.Shots.Add(new Shot { As = (string)shots[j]["as"], Ours = ours ? (string)shots[j]["ours"] : null, Base = ours ? null : (string)shots[j]["base"] });
                }
                all[s.Name] = s;
            }
            return all;
        }

        /// <summary>The refit whose folder this is ("ships/NAME/"), or that this file is in ("ships/NAME/ROOM.png"); null for any other ship's.</summary>
        internal static Set Of(string path, out string file)
        {
            file = null;
            if (path == null || !path.StartsWith(Folder, StringComparison.Ordinal)) return null;
            int end = path.IndexOf('/', Folder.Length);
            Set s;
            if (end < 0 || !Sets.TryGetValue(path.Substring(Folder.Length, end - Folder.Length), out s)) return null;
            file = path.Substring(end + 1);
            return s;
        }

        /// <summary>Our picture for this file of a refit's, put where the game looks first; null if we have none, or a mod folder has its own.</summary>
        internal static Texture2D Picture(string asked)
        {
            string file;
            Set s = Of(asked, out file);
            if (s == null || file.Length == 0 || DataHandler.dictImages == null) return null;
            foreach (Shot shot in s.Shots)
            {
                if (shot.Ours == null || file != shot.As + ".png") continue;
                if (DataHandler.aModPaths != null)
                    foreach (string mod in DataHandler.aModPaths)
                        if (File.Exists(mod + "images/" + asked)) return null;
                Texture2D t;
                if (!made.TryGetValue(asked, out t) || t == null) made[asked] = t = Make(shot.Ours, asked);
                if (t != null) DataHandler.dictImages[asked] = t;
                return t;
            }
            return null;
        }

        private static Texture2D Make(string ours, string name)
        {
            byte[] data = Equipment.Art(ours);
            if (data == null) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            if (!t.LoadImage(data, true)) { UnityEngine.Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.name = name;
            return t;
        }

        /// <summary>The game found no pictures of this ship: if it is a refit of ours, these, the whole ship first, then the rooms it changes, so those are never the ones a full list leaves out.</summary>
        internal static void Fill(string folder, bool norm, Dictionary<string, Texture2D> into)
        {
            string file;
            Set s = Of(folder, out file);
            if (s == null || file.Length != 0) return;
            foreach (Shot shot in s.Shots)
            {
                Texture2D t = shot.Ours == null ? null : Picture(folder + shot.As + ".png");
                if (t != null) into[shot.As] = t;
            }
            if (into.Count == 0) return;       // no pictures of ours: the base ship's rooms alone would pass for the refit
            Dictionary<string, Texture2D> stock = DataHandler.LoadPNGFolder(Folder + s.Base + "/", norm);
            if (stock == null) return;
            foreach (Shot shot in s.Shots)
            {
                Texture2D t;
                if (shot.Base != null && stock.TryGetValue(shot.Base, out t) && t != null) into[shot.As] = t;
            }
        }

        [HarmonyPatch(typeof(DataHandler), "LoadPNGFolder", new[] { typeof(string), typeof(bool) })]
        internal static class OfShip
        {
            private static void Postfix(string directoryPath, bool bNorm, Dictionary<string, Texture2D> __result)
            {
                try { if (__result != null && __result.Count == 0) Fill(directoryPath, bNorm, __result); }
                catch (Exception e) { Report.Once("The pictures of a refitted ship could not be shown", e); }
            }
        }

        /// <summary>The picture of the whole ship, asked for by its file: the arena's list of ships does.</summary>
        [HarmonyPatch(typeof(DataHandler), "LoadPNG", new[] { typeof(string), typeof(bool), typeof(bool) })]
        internal static class OfFile
        {
            private static void Prefix(string strFileName)
            {
                try { Picture(strFileName); }
                catch (Exception e) { Report.Once("The picture of a refitted ship could not be shown", e); }
            }
        }
    }
}
