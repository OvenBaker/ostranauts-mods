using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Torchship
{
    /// <summary>
    /// Standing heaters drawn with the pipes between them (PipeModel says which). A ship's heaters are looked at when one of them
    /// has come, gone or become another of its forms, which is also what turning one, breaking, mending or switching it is to the game, and
    /// at no other time. Each picture is made once, the first time a heater wears it, and kept with the game's own: a heater that is
    /// loose, or being placed, has its definition's picture, which is the one it has alone.
    /// </summary>
    internal static class HeaterPipes
    {
        private static readonly HashSet<Ship> Changed = new HashSet<Ship>();
        private sealed class Seen { internal bool Whole; }
        private static readonly ConditionalWeakTable<Ship, Seen> Ships = new ConditionalWeakTable<Ship, Seen>();
        private const string Sheet = "ItmTsHeaterPipes", Failed = "Joining the pipes of a ship's heaters failed; they are drawn as if each stood alone";

        /// <summary>A heater has come aboard or gone. One that comes to a ship already drawn is drawn at once, so that switching one shows no gap; the rest waits for the frame.</summary>
        internal static void Change(Ship ship, bool there)
        {
            Changed.Add(ship);
            if (there && Ships.GetOrCreateValue(ship).Whole) Draw(ship);
        }

        /// <summary>Every frame, for ships with a change; most frames there is none.</summary>
        internal static void Tick()
        {
            if (Changed.Count == 0) return;
            List<Ship> now = new List<Ship>(Changed);
            Changed.Clear();
            foreach (Ship ship in now)
            {
                if (ship == null || ship.bDestroyed) continue;
                Draw(ship);
                Ships.GetOrCreateValue(ship).Whole = true;
            }
        }

        private static void Draw(Ship ship)
        {
            List<Item> items = new List<Item>();
            string[] looks;
            try
            {
                List<PipeModel.Stand> stands = new List<PipeModel.Stand>();
                foreach (CondOwner co in Electrojets.Fitted(ship))
                {
                    Item item = co.Item;
                    if (item == null) continue;
                    Vector3 at = co.tf.position;
                    items.Add(item);
                    stands.Add(new PipeModel.Stand { Kind = Electrojets.Heater(co), X = at.x, Y = at.y, Turn = (int)Math.Round(item.fLastRotation / 90.0) });
                }
                looks = PipeModel.Join(stands);
                for (int i = 0; i < items.Count; i++)
                    foreach (string picture in new[] { items[i].jid.strImg, items[i].jid.strImgNorm, items[i].jid.strImgDamaged })
                        if (looks[i] != null && !string.IsNullOrEmpty(picture)) Make(PipeModel.Named(picture, looks[i]), picture == items[i].jid.strImgNorm);
            }
            catch (Exception e) { Report.Once(Failed, e); looks = new string[items.Count]; }
            for (int i = 0; i < items.Count; i++)
            {
                JsonItemDef own = items[i].jid;
                string picture = PipeModel.Named(own.strImg, looks[i]);
                if (items[i].ImgOverride != picture) items[i].SetAlt(picture, PipeModel.Named(own.strImgNorm, looks[i]), string.IsNullOrEmpty(own.strImgDamaged) ? own.strImgDamaged : PipeModel.Named(own.strImgDamaged, looks[i]), own.strDmgColor);
            }
        }

        /// <summary>Has a picture ready before anything asks the game for it: the game would show its own "missing" for one that cannot be made.</summary>
        private static void Make(string name, bool norm)
        {
            Texture2D made;
            Equipment.Picture(name + ".png", norm);
            if (!DataHandler.dictImages.TryGetValue(name + ".png", out made) || made == null) throw new InvalidOperationException("there is no picture " + name);
        }

        /// <summary>The picture of this name, if it is one of a heater with its pipes; the caller keeps it.</summary>
        internal static Texture2D Picture(string asked, bool norm)
        {
            string alone, look;
            ElectrojetModel.Heater kind = PipeModel.Read(asked, out alone, out look);
            if (kind == null) return null;
            byte[] raw = PipeModel.Compose(kind, Pixels(alone), look, Pixels(norm ? Sheet + "n" : Sheet), Pixels(Sheet), norm);
            int w = 16 * kind.Rows[0].Length, h = raw.Length / 4 / w;
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) { int at = 4 * ((h - 1 - i / w) * w + i % w); px[i] = new Color32(raw[at], raw[at + 1], raw[at + 2], raw[at + 3]); }       // the engine counts rows from the bottom
            Texture2D tex = new Texture2D(w, h, TextureFormat.ARGB32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply();
            if (!norm) return tex;
            Texture2D lit = ShaderSetup.NormalPNGtoDXTnm(tex);
            UnityEngine.Object.Destroy(tex);
            return lit;
        }

        private static readonly Dictionary<string, byte[]> Read = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        /// <summary>One of our pictures as bytes, red, green, blue and alpha, from the top left. Read once.</summary>
        private static byte[] Pixels(string name)
        {
            byte[] raw;
            if (Read.TryGetValue(name, out raw)) return raw;
            byte[] data = Equipment.Art(name + ".png");
            if (data == null) throw new InvalidOperationException("there is no picture " + name);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            tex.LoadImage(data);
            Color32[] px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            UnityEngine.Object.Destroy(tex);
            raw = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { int at = 4 * ((h - 1 - i / w) * w + i % w); raw[at] = px[i].r; raw[at + 1] = px[i].g; raw[at + 2] = px[i].b; raw[at + 3] = px[i].a; }
            return Read[name] = raw;
        }
    }
}
