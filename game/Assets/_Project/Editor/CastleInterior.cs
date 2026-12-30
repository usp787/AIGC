using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// What the rooms inside the castle share: polished marble, runners, things with candles, dark columns that frame the
    /// picture, and the light that falls through windows. The rooms are 5 units deep, and every material keeps its name, so
    /// the rooms share the materials too.
    /// </summary>
    static class CastleInterior
    {
        public const float WallZ = 5f;
        /// <summary>From the end of what the picture may show to the column in the foreground that hides the way out.</summary>
        public const float ColumnIn = 4.3f;
        /// <summary>Depth of the columns in the foreground.</summary>
        const float ColumnZ = -8f;

        // ------------------------------------------------------------------------------------------------------------
        // Floor

        /// <summary>The polished floor. The planes are the depth of the thing in front of the wall, and of the wall.</summary>
        public static Material Marble(string name, string picture, Vector2 planes)
        {
            var marble = Shaded(name, "AIGC/Castle Floor");
            marble.SetTexture("_BaseMap", Picture(picture));
            marble.SetTexture("_ReliefMap", Picture(picture + "Relief"));
            marble.SetColor("_BaseColor", Color.white);
            marble.SetFloat("_Relief", 0f);
            marble.SetFloat("_Smoothness", 0.72f);
            marble.SetFloat("_Contact", 0.8f);
            marble.SetFloat("_Mirror", 0.62f);
            marble.SetColor("_MirrorTint", new Color(1f, 0.90f, 0.86f));
            marble.SetColor("_MirrorRest", new Color(0.05f, 0.022f, 0.02f));
            marble.SetVector("_Planes", planes);
            marble.SetFloat("_Blur", 0.0026f);
            marble.SetFloat("_Fade", 11f);
            marble.DisableKeyword("_PUDDLES");
            marble.SetFloat("_Puddles", 0f);
            Keep(marble);
            return marble;
        }

        /// <summary>Depths at which the brightness of a floor is set, from the wall to the camera.</summary>
        public static readonly float[] Rows = { WallZ + 0.3f, 4f, 3.1f, 2.7f, 2.3f, 1.8f, 1.2f, 0.6f, 0f, -1f, -2f, -3f, -4.5f, -6f, -8f, -10f };

        /// <summary>Darker at the wall and toward the camera.</summary>
        public static float Lane(float z) => z > 1f ? Mathf.Lerp(1f, 0.6f, (z - 1f) / 4f) : Mathf.Lerp(1f, 0.35f, RigMath.Ease(Mathf.InverseLerp(-2f, -9f, z)));

        public static Material Cloth()
        {
            var cloth = Shaded("Hall carpet", "AIGC/Village Street");
            cloth.SetTexture("_BaseMap", Picture("Carpet"));
            cloth.SetColor("_BaseColor", new Color(1.5f, 1.25f, 1.2f));
            cloth.SetFloat("_Relief", 0f);
            cloth.SetFloat("_Smoothness", 0.05f);
            cloth.SetFloat("_Earth", 0.05f);
            cloth.SetFloat("_Contact", 0.75f);
            cloth.SetFloat("_Wear", 0f);
            Keep(cloth);
            return cloth;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Things with candles

        static Material Flame() => Halo("Flame", 2.6f, 1.5f, 32);

        static Renderer[] Burning(Transform parent, CastleKit.Measure m, float x, float foot, float z, float unit) =>
            Enumerable.Range(0, m.points.Length / 2).SelectMany(i =>
            {
                var at = new Vector3(x + (m.points[i * 2] - m.axis) / unit, foot + ((m.foot > 0f ? m.foot : m.bottom) - m.points[i * 2 + 1]) / unit + 0.05f, z - 0.03f);
                return new Renderer[]
                {
                    Glow(parent, "Chandelier glow", Halo("Chandelier glow", 0.34f, 2.2f, 31), at, Vector2.one * 0.95f, Candle),
                    Glow(parent, "Flame", Flame(), at + Vector3.up * 0.04f, new Vector2(0.075f, 0.21f), new Color(1f, 0.72f, 0.34f)),
                };
            }).ToArray();

        /// <summary>Hangs in front of the wall, high enough to pass under.</summary>
        public static void Chandelier(Transform root, string name, float x)
        {
            var gold = Painted("Chandelier", "Chandelier", 30, new Color(0.52f, 0.42f, 0.36f), new Color(0.40f, 0.31f, 0.27f), new Vector2(7f, 12f));
            gold.SetFloat("_LampShare", 0.25f);
            gold.SetFloat("_Boost", 0.4f);
            gold.SetFloat("_BoostStart", 0.75f);
            Keep(gold);
            const float unit = 168f, foot = 7.1f, z = 0.9f;
            var hanging = Child(root, name);
            Standing(hanging, "Chandelier", gold, "Chandelier", x, z, unit, foot);
            var glows = Burning(hanging, Of("Chandelier"), x, foot, z, unit);
            var light = Lamp(hanging, "Chandelier light", new Vector3(x, foot + 1.4f, z - 0.5f), Candle, 26f, 13f);
            Flicker(light, 0.12f, 3.6f, glows);
        }

        /// <summary>Stands on the floor between the wall and the lane.</summary>
        public static void Candelabrum(Transform root, string name, float x, float z, float height, float intensity)
        {
            var gold = Painted("Candelabrum", "Candelabrum", 24, new Color(0.34f, 0.27f, 0.23f), new Color(0.62f, 0.50f, 0.40f), new Vector2(0f, 2.4f));
            gold.SetFloat("_LampShare", 0.2f);
            gold.SetFloat("_Boost", 0.4f);
            gold.SetFloat("_BoostStart", 0.75f);
            Keep(gold);
            var m = Of("Candelabrum");
            float unit = (m.foot - m.top) / height;
            var standing = Child(root, name);
            Standing(standing, "Candelabrum", gold, "Candelabrum", x, z, unit);
            var glows = Burning(standing, m, x, 0f, z, unit);
            var light = Lamp(standing, "Candelabrum light", new Vector3(x, height + 0.15f, z - 0.35f), Candle, intensity, 6.5f);
            Flicker(light, 0.18f, 4f, glows);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Frame and light

        /// <summary>
        /// Columns close to the camera, like the sides of a stage. They come into the picture at both ends of the walk, so
        /// close that their feet and heads lie outside it.
        /// </summary>
        public static void Frame(Transform root, string picture, float scale, params float[] places)
        {
            string name = picture == "HallPillar" ? "Frame columns" : $"Frame {picture}";
            var dark = Painted(name, picture, 40, new Color(0.62f, 0.52f, 0.50f), new Color(0.78f, 0.66f, 0.60f), new Vector2(0f, 9f));
            dark.SetFloat("_LampShare", 0.15f);
            Keep(dark);
            foreach (float x in places)
                Standing(root, name, dark, picture, x, ColumnZ, scale);
        }

        /// <summary>A weak light from the front keeps the bodies readable between the lamps.</summary>
        public static Light Fill(Transform root, Color color, float intensity)
        {
            var fill = Child(root, "Fill").gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = color;
            fill.intensity = intensity;
            fill.shadows = LightShadows.Soft;
            fill.shadowStrength = 0.7f;
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            fill.transform.rotation = Quaternion.Euler(58f, 160f, 0f);
            return fill;
        }

        /// <summary>The air of the hall and the gallery.</summary>
        public static void HallAir(Transform root) => Volume(root, "HallVolume", profile =>
        {
            var bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.7f);
            var color = Effect<ColorAdjustments>(profile);
            color.postExposure.Override(0.12f);
            color.contrast.Override(12f);
            color.saturation.Override(6f);
            var vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.36f);
            vignette.smoothness.Override(0.5f);
        });

        /// <summary>
        /// The light of a window on the floor and in the dust of the air. The material shows on every surface what falls
        /// through the window there, so both fit together. Set its picture and place with <paramref name="set"/>.
        /// </summary>
        /// <param name="name">Start of the names of the materials and meshes.</param>
        /// <param name="span">Left and right end of the sheets.</param>
        /// <param name="top">Height of the sheets.</param>
        /// <param name="depths">Nearest and farthest depth that the light reaches.</param>
        /// <param name="sheets">Number of sheets in the air.</param>
        /// <param name="strength">Light that the marble takes, light that lies on it, and light in the dust.</param>
        /// <param name="dust">Tint of the dust. Yellow light on it looks green against violet and black.</param>
        public static Renderer[] CastLight(Transform root, string name, Vector2 span, float top, Vector2 depths, int sheets, Vector3 strength, Color dust, Action<Material> set)
        {
            Material Made(string part, bool lightsUp, float intensity, Vector2 blur, float streaks, int queue)
            {
                var light = Shaded($"{name} {part}", "AIGC/Cast Light");
                set(light);
                light.SetFloat("_SrcBlend", (float)(lightsUp ? UnityEngine.Rendering.BlendMode.DstColor : UnityEngine.Rendering.BlendMode.One));
                light.SetFloat("_Intensity", intensity);
                light.SetVector("_Blur", blur);
                light.SetFloat("_Dust", streaks);
                if (!lightsUp)
                    light.SetColor("_Colour", dust);
                light.renderQueue = queue;
                Keep(light);
                return light;
            }
            MeshRenderer Flat(string part, Material material, float height)
            {
                var mesh = new AstraMesh();
                float[] rows = { depths.y, Mathf.Lerp(depths.y, depths.x, 0.15f), Mathf.Lerp(depths.y, depths.x, 0.8f), depths.x };
                for (int i = 0; i < rows.Length; i++)
                {
                    var share = new Color(1f, 1f, 1f, i == rows.Length - 1 ? 0f : 1f);
                    int k = mesh.Point(new Vector3(span.x, height, rows[i]), 0f, 0f, share);
                    mesh.Point(new Vector3(span.y, height, rows[i]), 1f, 0f, share);
                    if (i > 0)
                        mesh.Quad(k - 2, k - 1, k + 1, k);
                }
                var flat = mesh.Save(root, $"{name} {part}", material, false, Output);
                flat.receiveShadows = false;
                return flat;
            }
            // First what the floor takes up, then what lies on it like a film of light, then the air.
            var taken = Flat("on the floor", Made("on the floor", true, strength.x, new Vector2(0.6f, 0.28f), 0f, 3000), 0.03f);
            var film = Flat("film", Made("film", false, strength.y, new Vector2(1f, 0.32f), 0f, 3001), 0.035f);
            var air = new AstraMesh();
            for (int i = 0; i < sheets; i++)
            {
                // Away from the window, between the sheets of the depth buffer of the wall and the nearest place.
                float t = (i + 0.5f) / sheets, z = Mathf.Lerp(depths.y, depths.x, t);
                var share = new Color(1f, 1f, 1f, 1f - 0.7f * t);
                int k = air.Point(new Vector3(span.x, 0.04f, z), 0f, 0f, share);
                air.Point(new Vector3(span.x, top, z), 0f, 1f, share);
                air.Point(new Vector3(span.y, top, z), 1f, 1f, share);
                air.Point(new Vector3(span.y, 0.04f, z), 1f, 0f, share);
                air.Quad(k, k + 1, k + 2, k + 3);
            }
            var shafts = air.Save(root, $"{name} in the air", Made("in the air", false, strength.z / sheets, new Vector2(3.8f, 0.22f), 0.8f, 3010), false, Output);
            shafts.receiveShadows = false;
            return new Renderer[] { taken, film, shafts };
        }
    }
}
