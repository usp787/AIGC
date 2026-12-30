using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// What the builders of the castle rooms share: the pictures of tools/pipeline/build_castle_rooms.py and their measures,
    /// materials and lamps. Assets go to Castle/Generated.
    /// </summary>
    static class CastleKit
    {
        public const string Root = "Assets/_Project/Castle";
        public const string Output = Root + "/Generated";
        public static readonly Color Amber = new(1f, 0.62f, 0.28f), Candle = new(1f, 0.60f, 0.27f);

        // ------------------------------------------------------------------------------------------------------------
        // Measures

        /// <summary>The part of a source picture that a texture covers, in pixels from its top left.</summary>
        [Serializable]
        public sealed class Measure
        {
            public string name;
            public float left, top, right, bottom, scale, axis, foot, half;
            public float[] points;
            public float Width => right - left;
            public float Height => bottom - top;
        }

        [Serializable]
        sealed class Measures
        {
            public Measure[] pictures;
        }

        static Measure[] measures;

        public static Measure Of(string name) => measures.Single(m => m.name == name);

        /// <summary>Reads the measures and sets the import of every picture. Call it first.</summary>
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder(Root, "Generated");
            string path = $"{Root}/measures.json";
            if (!File.Exists(path))
                throw new InvalidOperationException($"Missing {path}. Run tools/pipeline/build_castle_rooms.py.");
            measures = JsonUtility.FromJson<Measures>(File.ReadAllText(path)).pictures;
            string[] repeatsBoth = { "Flagstones", "FlagstonesRelief", "HallFloor", "HallFloorRelief", "ChapelFloor", "ChapelFloorRelief", "Masonry" };
            string[] repeatsAcross = { "SkyHeat", "CurtainWall", "CurtainWallRelief", "Balustrade", "BalustradeRelief", "Carpet", "BridgeArch", "BridgeArchRelief",
                "GalleryWall", "GalleryWallRelief", "GalleryLight" };
            foreach (string file in Directory.GetFiles(Root, "*.png"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                bool data = name.EndsWith("Relief") || name == "SkyHeat";
                Configure($"{Root}/{name}.png", data, repeatsBoth.Contains(name) || repeatsAcross.Contains(name), repeatsBoth.Contains(name), name == "SkyPalette",
                    repeatsBoth.Contains(name) || name == "Carpet");
            }
        }

        static void Configure(string path, bool data, bool across, bool up, bool exact, bool level)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !data;
            importer.alphaSource = data ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false; // The pipeline already carries the colours past the edges.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.mipmapEnabled = !exact;
            importer.wrapModeU = across ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.wrapModeV = up ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            // Paving is seen at a low angle.
            importer.anisoLevel = level ? 8 : 1;
            importer.textureCompression = exact ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Materials

        public static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/{name}.png")
            ?? throw new InvalidOperationException($"Missing {Root}/{name}.png. Run tools/pipeline/build_castle_rooms.py.");

        public static Material Shaded(string name, string shader)
        {
            string path = $"{Output}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new InvalidOperationException($"Shader {shader} not found.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            return m;
        }

        /// <summary>
        /// A picture that takes light. The pictures are drawn in the given order, back to front, before the paving, which
        /// mirrors them. Orders stay below 50, where render queues stop counting as solid.
        /// </summary>
        public static Material Painted(string name, string texture, int order, Color foot, Color top, Vector2 span, string relief = null)
        {
            var material = Shaded(name, "AIGC/Village Painted Lit");
            material.SetTexture("_BaseMap", Picture(texture));
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_Shade", foot);
            material.SetColor("_ShadeTop", top);
            material.SetVector("_ShadeSpan", span);
            if (relief != null)
                material.SetTexture("_ReliefMap", Picture(relief));
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = (int)RenderQueue.AlphaTest + order;
            return material;
        }

        /// <summary>A thin line of light along the edges of a painted picture that face the burning sky.</summary>
        public static void Rim(Material material, Vector4 sun, Color color, float width)
        {
            material.SetVector("_Sun", sun);
            material.SetColor("_RimColor", color);
            material.SetFloat("_RimWidth", width);
            material.SetVector("_RimReach", new Vector4(26f, 0.45f));
        }

        /// <summary>The burning sky, with nothing but mist under the clouds.</summary>
        public static Material Sky(string name, Color mist, Vector2 mistSpan)
        {
            var sky = Shaded(name, "AIGC/Thermal Sky");
            sky.SetTexture("_HeatMap", Picture("SkyHeat"));
            sky.SetTexture("_Palette", Picture("SkyPalette"));
            sky.SetColor("_Mist", mist);
            sky.SetVector("_MistSpan", mistSpan);
            sky.SetFloat("_Contrast", 1.12f);
            sky.SetFloat("_Level", -0.04f);
            sky.SetFloat("_Brightness", 1f);
            // Red only. More green turns the yellow into lemon.
            sky.SetColor("_Glow", new Color(0.5f, 0.05f, 0f));
            return sky;
        }

        /// <summary>Wet flagstones that mirror what stands at the given depths.</summary>
        public static Material Paving(string name, Vector2 planes, float fade)
        {
            var paving = Shaded(name, "AIGC/Castle Floor");
            paving.SetTexture("_BaseMap", Picture("Flagstones"));
            paving.SetTexture("_ReliefMap", Picture("FlagstonesRelief"));
            paving.SetColor("_BaseColor", new Color(0.74f, 0.78f, 1f));
            paving.SetFloat("_Relief", 0.8f);
            paving.SetFloat("_Smoothness", 0.55f);
            paving.SetFloat("_Contact", 0.75f);
            paving.SetFloat("_Mirror", 0.85f);
            paving.SetColor("_MirrorTint", Color.white);
            paving.SetColor("_MirrorRest", new Color(0.30f, 0.07f, 0.10f));
            paving.SetVector("_Planes", planes);
            paving.SetFloat("_Blur", 0.0022f);
            paving.SetFloat("_Fade", fade);
            paving.EnableKeyword("_PUDDLES");
            paving.SetFloat("_Puddles", 1f);
            paving.SetVector("_Wet", new Vector4(4.2f, 0.44f));
            Keep(paving);
            return paving;
        }

        /// <summary>One flat colour or picture without light.</summary>
        public static Material Plain(string name, Color color, int order, Texture texture = null)
        {
            var material = Shaded(name, "AIGC/ForestBackdrop");
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            bool solid = texture == null;
            material.SetFloat("_SrcBlend", (float)(solid ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(solid ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", solid ? 1f : 0f);
            material.renderQueue = solid ? (int)RenderQueue.Geometry : (int)RenderQueue.AlphaTest + order;
            Keep(material);
            return material;
        }

        /// <summary>A round glow that is added to the picture. An order from 1 to 49 puts it among the pictures, so the paving mirrors it.</summary>
        public static Material Halo(string name, float intensity, float core, int order)
        {
            var material = Shaded(name, "AIGC/Stage Glow");
            material.SetFloat("_Intensity", intensity);
            material.SetFloat("_Core", core);
            material.renderQueue = order > 0 ? (int)RenderQueue.AlphaTest + order : (int)RenderQueue.Transparent + 5;
            Keep(material);
            return material;
        }

        public static Material Mist(string name, Color color, float top, Vector2 cells, float drift, float torn, int order)
        {
            var material = Shaded(name, "AIGC/Castle Mist");
            material.SetColor("_Color", color);
            material.SetFloat("_Top", top);
            material.SetVector("_Cells", cells);
            material.SetFloat("_Drift", drift);
            material.SetFloat("_Torn", torn);
            material.renderQueue = order > 0 ? (int)RenderQueue.AlphaTest + order : (int)RenderQueue.Transparent;
            Keep(material);
            return material;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Meshes

        /// <summary>An upright picture from (left, bottom) to (right, top) at a depth, with the given part of its texture.</summary>
        public static MeshRenderer Sheet(Transform parent, string name, Material material, float left, float right, float bottom, float top, float z,
            Rect? part = null, bool shadows = false)
        {
            Rect uv = part ?? new Rect(0f, 0f, 1f, 1f);
            // Around the middle of its foot, so sheets of one name and size share their mesh.
            float half = (right - left) / 2f, height = top - bottom;
            var mesh = new AstraMesh();
            int k = mesh.Point(new Vector3(-half, 0f), uv.xMin, uv.yMin, Color.white);
            mesh.Point(new Vector3(-half, height), uv.xMin, uv.yMax, Color.white);
            mesh.Point(new Vector3(half, height), uv.xMax, uv.yMax, Color.white);
            mesh.Point(new Vector3(half, 0f), uv.xMax, uv.yMin, Color.white);
            mesh.Quad(k, k + 1, k + 2, k + 3);
            var sheet = mesh.Save(parent, name, material, shadows, Output);
            sheet.transform.localPosition = new Vector3(left + half, bottom, z);
            sheet.receiveShadows = false;
            return sheet;
        }

        /// <summary>A picture at the pixels per unit it was drawn at, or at another scale, with its axis at X and its foot on the ground.</summary>
        public static MeshRenderer Standing(Transform parent, string name, Material material, string texture, float x, float z, float scale = 0f, float ground = 0f, bool shadows = false)
        {
            var m = Of(texture);
            float unit = scale > 0f ? scale : m.scale, foot = m.foot > 0f ? m.foot : m.bottom;
            return Sheet(parent, name, material, x + (m.left - m.axis) / unit, x + (m.right - m.axis) / unit,
                ground + (foot - m.bottom) / unit, ground + (foot - m.top) / unit, z, null, shadows);
        }

        /// <summary>A card of one unit for glows. Cards of one name share a mesh and a colour, and their size is their scale.</summary>
        public static MeshRenderer Glow(Transform parent, string name, Material material, Vector3 position, Vector2 size, Color color)
        {
            color = color.linear; // Shaders take vertex colours as they are.
            var mesh = new AstraMesh();
            int k = mesh.Point(new Vector3(-0.5f, -0.5f), 0f, 0f, color);
            mesh.Point(new Vector3(-0.5f, 0.5f), 0f, 1f, color);
            mesh.Point(new Vector3(0.5f, 0.5f), 1f, 1f, color);
            mesh.Point(new Vector3(0.5f, -0.5f), 1f, 0f, color);
            mesh.Quad(k, k + 1, k + 2, k + 3);
            var card = mesh.Save(parent, name, material, false, Output);
            card.receiveShadows = false;
            card.transform.position = position;
            card.transform.localScale = new Vector3(size.x, size.y, 1f);
            return card;
        }

        /// <summary>
        /// Level ground from one depth to another. The tint is the brightness at a point, and its alpha the share of the
        /// mirror.
        /// </summary>
        public static MeshRenderer Ground(Transform parent, string name, Material material, float left, float right, float[] rows, float step, Vector2 tile, float height,
            Func<float, float, Color> tint)
        {
            var mesh = new AstraMesh();
            int columns = Mathf.CeilToInt((right - left) / step) + 1;
            for (int i = 0; i < columns; i++)
            {
                float x = Mathf.Min(left + i * step, right);
                for (int j = 0; j < rows.Length; j++)
                {
                    int k = mesh.Point(new Vector3(x, height, rows[j]), x / tile.x, rows[j] / tile.y, tint(x, rows[j]));
                    if (i > 0 && j > 0)
                        mesh.Quad(k - rows.Length - 1, k - 1, k, k - rows.Length);
                }
            }
            return mesh.Save(parent, name, material, false, Output);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Lights and air

        public static Light Lamp(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = Child(parent, name).gameObject.AddComponent<Light>();
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        public static Light Spot(Transform parent, string name, Vector3 from, Vector3 to, Color color, float intensity, float angle, float range)
        {
            var light = Lamp(parent, name, from, color, intensity, range);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.5f;
            light.transform.rotation = Quaternion.LookRotation(to - from);
            return light;
        }

        /// <summary>Candlelight: the lamp and its glows flicker together.</summary>
        public static void Flicker(Light light, float depth, float speed, params Renderer[] glow)
        {
            var flicker = light.gameObject.AddComponent<FireFlicker>();
            flicker.Intensity = light.intensity;
            flicker.Depth = depth;
            flicker.Speed = speed;
            flicker.Drift = 0f;
            flicker.Glow = glow;
        }

        /// <summary>Slow specks in a box: dust in candlelight, or embers that the wind carries.</summary>
        public static ParticleSystem Specks(Transform parent, string name, Material material, Vector3 position, Vector3 size, int count, uint seed, Color color,
            Vector2 speck, Vector2 life, Vector3 wind, float noise)
        {
            var specks = Child(parent, name).gameObject.AddComponent<ParticleSystem>();
            specks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            specks.transform.position = position;
            specks.useAutoRandomSeed = false;
            specks.randomSeed = seed;
            var main = specks.main;
            main.maxParticles = count;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(speck.x, speck.y);
            main.startColor = color;
            var emission = specks.emission;
            emission.rateOverTime = count / ((life.x + life.y) * 0.5f);
            var shape = specks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var turbulence = specks.noise;
            turbulence.enabled = true;
            turbulence.strength = noise;
            turbulence.frequency = 0.3f;
            turbulence.scrollSpeed = 0.08f;
            var velocity = specks.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x);
            velocity.y = new ParticleSystem.MinMaxCurve(wind.y);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z);
            FadeInAndOut(specks, 0.2f, 0.7f);
            var renderer = specks.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return specks;
        }

        public static void FadeInAndOut(ParticleSystem particles, float full, float fades)
        {
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, fades), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        /// <summary>The light of the burning sky. It is brightest behind the castle, so the shadows fall toward the camera.</summary>
        public static Light BurningSky(Transform root, Transform player)
        {
            Ambient(new Color(0.40f, 0.26f, 0.50f), new Color(0.42f, 0.24f, 0.36f), new Color(0.12f, 0.07f, 0.13f));
            var glow = Child(root, "Burning sky").gameObject.AddComponent<Light>();
            glow.type = LightType.Directional;
            glow.color = new Color(1f, 0.60f, 0.38f);
            glow.intensity = 1.35f;
            glow.shadows = LightShadows.Soft;
            glow.shadowStrength = 0.85f;
            glow.lightmapBakeType = LightmapBakeType.Realtime;
            glow.transform.rotation = Quaternion.Euler(34f, 202f, 0f);
            Tone(root, player, glow, new Color(0.90f, 0.76f, 0.94f), new Color(0.62f, 0.20f, 0.03f));
            Volume(root, "GateVolume", profile =>
            {
                var bloom = Effect<Bloom>(profile);
                bloom.threshold.Override(0.92f);
                bloom.intensity.Override(0.65f);
                bloom.scatter.Override(0.68f);
                var color = Effect<ColorAdjustments>(profile);
                color.postExposure.Override(0.1f);
                color.contrast.Override(10f);
                color.saturation.Override(2f);
                var vignette = Effect<Vignette>(profile);
                vignette.intensity.Override(0.33f);
                vignette.smoothness.Override(0.5f);
            });
            return glow;
        }

        public static void Ambient(Color sky, Color equator, Color ground)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
        }

        public static void Volume(Transform parent, string name, Action<VolumeProfile> set)
        {
            string path = $"{Root}/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            set(profile);
            Keep(profile);
            var volume = Child(parent, name).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        public static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
                return component;
            component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        /// <summary>
        /// The characters bring their own light. This tints it for the room and adds a rim. Without a skyline, the light
        /// reaches every place.
        /// </summary>
        public static SunlitTone Tone(Transform parent, Transform player, Light light, Color tone, Color rim)
        {
            var stage = Child(parent, "Tone of the characters").gameObject.AddComponent<SunlitTone>();
            stage.Subject = player;
            stage.Sun = light;
            stage.Skyline = Array.Empty<float>();
            stage.Lit = stage.Shade = tone;
            stage.Rim = rim;
            return stage;
        }
    }
}
