using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdAspera
{
    /// <summary>
    /// Sun/AirLight and Sun/Moonlight. Colours the game's own sun lights by the air the light has come through, so that nothing
    /// changes at the height where the game swaps its set of lights, and adds one more light for the planet or moon that throws
    /// most sunlight back at the ship. Changing a light's colour costs nothing: its shadows are only redrawn when it moves.
    /// </summary>
    internal static class SunColour
    {
        private const float SpaceRed = 127f / 255f, SpaceBlue = 80f / 255f;             // the game's sun in space
        private static readonly double SpaceBright = AirLight.Bright(SpaceRed, SpaceRed, SpaceBlue);
        private static readonly Dictionary<Visibility, Color> stock = new Dictionary<Visibility, Color>();
        private static AirLight.Light light = new AirLight.Light();
        private static Ship lastShip;
        private static float worked = -10f, blocked;
        private static bool behind;

        private static Transform moonHolder;
        private static Visibility moon;
        private static float moonAngle = 1000f;
        private static double moonStrength;
        private static double[] moonHue = { 1, 1, 1 };
        private static double moonX, moonY;

        internal static double Thick { get { return light.Thick; } }

        /// <summary>The body whose surface is nearest for its size, and so the one whose air and shadow count.</summary>
        private static BodyOrbit Near(Ship ship, out double d)
        {
            BodyOrbit best = null;
            double least = double.MaxValue;
            d = 0;
            foreach (BodyOrbit bo in CrewSim.system.aBOs.Values)
            {
                if (!World(bo)) continue;
                double x = ship.objSS.vPosx - bo.dXReal, y = ship.objSS.vPosy - bo.dYReal, r = Math.Sqrt(x * x + y * y);
                if (r / bo.fRadius < least) { least = r / bo.fRadius; best = bo; d = r; }
            }
            return best;
        }

        private static bool World(BodyOrbit bo) { return bo != null && bo.strName != "Sol" && !bo.IsPlaceholder() && !bo.IsAsteroidField && bo.fRadiusKM > 2.0; }

        /// <summary>Whether a body lies across the line from the ship to a point (AU from the ship).</summary>
        private static bool Across(Ship ship, BodyOrbit bo, double tx, double ty)
        {
            double t = Math.Sqrt(tx * tx + ty * ty), bx = bo.dXReal - ship.objSS.vPosx, by = bo.dYReal - ship.objSS.vPosy, along = (bx * tx + by * ty) / t;
            if (along <= 0 || along >= t) return false;
            double ox = bx - along * tx / t, oy = by - along * ty / t;
            return ox * ox + oy * oy < bo.fRadius * bo.fRadius;
        }

        private static void Work(Ship ship)
        {
            BodyOrbit sol = CrewSim.system.aBOs["Sol"];
            double d, sx = sol.dXReal - ship.objSS.vPosx, sy = sol.dYReal - ship.objSS.vPosy;
            BodyOrbit near = Near(ship, out d);
            light = new AirLight.Light();
            behind = false;
            moonStrength = 0;
            if (near == null || !(d > 0)) return;
            double s = Math.Sqrt(sx * sx + sy * sy), px = ship.objSS.vPosx - near.dXReal, py = ship.objSS.vPosy - near.dYReal, km = near.fRadiusKM / near.fRadius;
            AirLight air;
            if (!AirLight.Airs.TryGetValue(near.strName, out air) || near.aAtmospheres == null || near.aAtmospheres.Length == 0) air = null;
            light = AirLight.At(air, near.fRadiusKM, d * km - near.fRadiusKM, (px * sx + py * sy) / (d * s), h =>
            {
                JsonAtmosphere a = near.GetAtmosphereAtDistance((near.fRadiusKM + h) / km);
                return a != null ? a.GetTotalKPA() : 0.0;
            });
            foreach (BodyOrbit bo in CrewSim.system.aBOs.Values)
            {
                if (!World(bo)) continue;
                if (bo != near && Across(ship, bo, sx, sy)) behind = true;             // the near one's own shadow is in the light already
                if (!(bo.fRadiusKM > 100.0)) continue;
                double x = ship.objSS.vPosx - bo.dXReal, y = ship.objSS.vPosy - bo.dYReal, r = Math.Sqrt(x * x + y * y);
                double qx = sol.dXReal - bo.dXReal, qy = sol.dYReal - bo.dYReal, q = Math.Sqrt(qx * qx + qy * qy);
                if (!(r > 0) || !(q > 0)) continue;
                double[] of;
                if (!AirLight.Shines.TryGetValue(bo.strName, out of)) of = AirLight.Rock;
                double strength = AirLight.Shine(of[0], r / bo.fRadius, (x * qx + y * qy) / (r * q)) * (1.0 - light.Thick);
                if (strength <= moonStrength || bo != near && Across(ship, near, -x, -y)) continue;
                moonStrength = strength;
                moonHue = AirLight.Hue(of[1], of[2], of[3]);
                moonX = -x; moonY = -y;
            }
        }

        /// <summary>Colours the lights. redraw: the ship has turned, or a door or wall has changed.</summary>
        internal static void Step(Ship ship, HashSet<Visibility> lights, bool redraw)
        {
            if (ship != lastShip || Time.unscaledTime - worked > 0.1f || Time.unscaledTime < worked)
            {
                bool other = ship != lastShip;
                lastShip = ship;
                worked = Time.unscaledTime;
                Work(ship);
                if (other) blocked = behind ? 1f : 0f;
            }
            blocked = Mathf.MoveTowards(blocked, behind ? 1f : 0f, Time.unscaledDeltaTime);
            Remember(lights);
            double[] bare = AirLight.Bare(Plugin.SpaceSunWarmth.Value);
            double open = (1.0 - blocked) * Plugin.SpaceSunBrightness.Value;
            bool first = true;
            foreach (Visibility v in lights)
            {
                if (v == null || v.GO == null) continue;
                Color was = stock[v];
                Vector3 at = v.LocalPosition;
                double bright = AirLight.Bright(was.r, was.g, was.b);
                bool sun = at.x < 0 && at.y > 0, main = sun && first;                  // the game's first light is where its sun in space was; the rest belong to thick air
                double strength;
                double[] hue;
                if (sun)
                {
                    strength = light.SunStrength * open * (main ? SpaceBright + (bright - SpaceBright) * light.Thick : bright * light.Thick) * (1.0 - 0.15 * light.Thick);
                    hue = light.Sun;
                }
                else { strength = light.FillStrength * (1.0 - blocked) * bright * light.Thick * 1.35; hue = light.Fill; }
                Color c = new Color((float)(strength * hue[0] * bare[0]), (float)(strength * hue[1] * bare[1]), (float)(strength * hue[2] * bare[2]), was.a);
                if (main) { SunLightPatch.Colour = c; first = false; }
                Show(v, c, strength, redraw);
            }
        }

        /// <summary>Lights out below what can be seen, and their shadows are redrawn when they come back.</summary>
        private static void Show(Visibility v, Color c, double strength, bool redraw)
        {
            bool on = strength > 0.004;
            v.LightColor = c;
            if (v.GO.activeSelf != on) { v.GO.SetActive(on); redraw = true; }
            if (redraw && on) v.bRedraw = true;
        }

        private static void Remember(HashSet<Visibility> lights)
        {
            bool fresh = stock.Count != lights.Count;
            if (!fresh) foreach (Visibility v in lights) if (v != null && !stock.ContainsKey(v)) { fresh = true; break; }
            if (!fresh) return;
            Dictionary<Visibility, Color> kept = new Dictionary<Visibility, Color>();
            foreach (Visibility v in lights)
            {
                if (v == null) continue;
                Color was;
                kept[v] = stock.TryGetValue(v, out was) ? was : v.LightColor;
            }
            stock.Clear();
            foreach (KeyValuePair<Visibility, Color> k in kept) stock[k.Key] = k.Value;
        }

        /// <summary>Whether this set of lights is the sun's. Caves, tunnels and seas have pale lights of their own, which are left alone.</summary>
        internal static bool Suns(HashSet<Visibility> lights)
        {
            string scene = ParallaxController.ActiveParallax;
            foreach (Visibility v in lights)
            {
                if (v == null) continue;
                Color c;
                if (!stock.TryGetValue(v, out c)) c = v.LightColor;
                if (c.b < 0.8f * c.r || c.r < 0.9f * c.b) return true;                  // the yellow and blue sets: space, and the clouds of Venus and Earth
                break;
            }
            return scene == "MarsAtmosphere" || scene == "EuropaAtmosphere";            // pale, but out in the open
        }

        /// <summary>Gives the lights back as the game made them.</summary>
        internal static void Restore(HashSet<Visibility> lights)
        {
            if (stock.Count == 0) return;
            Color was;
            foreach (Visibility v in lights) if (v != null && stock.TryGetValue(v, out was)) v.LightColor = was;
            stock.Clear();
        }

        /// <summary>The light of the brightest planet or moon in the sky, from where it is.</summary>
        internal static void Moon(Ship ship, bool on, bool opened)
        {
            double strength = on ? moonStrength * SpaceBright * Plugin.Moonlight.Value : 0.0;
            if (!(strength > 0.004))
            {
                if (moon != null && moon.GO != null && moon.GO.activeSelf) moon.GO.SetActive(false);
                return;
            }
            if (moon == null || moonHolder == null)
            {
                if (Visibility.visTemplate == null) return;
                Gone();
                moonHolder = new GameObject("AdAsperaMoonlight").transform;
                moonHolder.SetParent(CrewSim.goSun.transform.parent, false);
                moon = UnityEngine.Object.Instantiate(Visibility.visTemplate, moonHolder);
                moon.GO.name = "AdAsperaMoonlight";
                moon.Parent = moonHolder;
                moon.tfParent = moonHolder;
                moon.Radius = 1000f;
                moon.ptOffset = default(Vector2);
                moon.LocalPosition = new Vector3(353.55f, 0f, 0f);                     // as far off as the game's sun
                moon.UpdateLightRegistration(true);
                moonAngle = 1000f;
            }
            double wx, wy;
            Sun.Deck(ship, moonX, moonY, out wx, out wy);
            float angle = (float)(Math.Atan2(wy, wx) * 180.0 / Math.PI);
            moonHolder.position = CrewSim.goSun.transform.position;
            bool turned = Mathf.Abs(Mathf.DeltaAngle(angle, moonAngle)) > 0.2f;
            if (turned) { moonAngle = angle; moonHolder.rotation = Quaternion.AngleAxis(angle, Vector3.forward); }
            double[] bare = AirLight.Bare(Plugin.SpaceSunWarmth.Value);
            Show(moon, new Color((float)(strength * moonHue[0] * bare[0]), (float)(strength * moonHue[1] * bare[1]), (float)(strength * moonHue[2] * bare[2]), 1f), strength, turned || opened);
        }

        private static void Gone()
        {
            if (moon != null) { moon.UpdateLightRegistration(false); UnityEngine.Object.Destroy(moon.gameObject); }
            if (moonHolder != null) UnityEngine.Object.Destroy(moonHolder.gameObject);
            moon = null; moonHolder = null;
        }

        /// <summary>For the moon alone, when AirLight is off: Step does this otherwise.</summary>
        internal static void WorkNow(Ship ship)
        {
            if (ship == lastShip && Time.unscaledTime - worked <= 0.1f && Time.unscaledTime >= worked) return;
            lastShip = ship;
            worked = Time.unscaledTime;
            Work(ship);
        }
    }
}
