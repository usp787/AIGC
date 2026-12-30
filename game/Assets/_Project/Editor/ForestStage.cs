using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Phase 3E stage passes for ForestHeroine.
    /// <list type="bullet">
    /// <item>Edge grass: overlapping clumps cut from the verge strip break up the long horizontal lines at the lips of
    /// the road and the ledge, with lower rows whose roots and ivy hang over the cut faces.</item>
    /// <item>Lighting: an Octopath-inspired pass. Soft shadows for the five canopy pools, with moon shafts and dust, a
    /// campfire at the start of the road, a light carried by the blade during strikes and a stage post-processing
    /// volume. <see cref="StageLighting"/> switches between the pass and the original lights at runtime, and
    /// <see cref="PipelineWarmup"/> creates the pipeline states traced in a benchmark run while the room loads.</item>
    /// </list>
    /// Each pass replaces only its own group under ForestEncounter/Scenery and its assets under Forest/Stage/Generated.
    /// Authored objects, the Astra generated group, prefabs, other scenes and the build list are preserved.
    /// </summary>
    public static class ForestStage
    {
        public const string Scene = HeroineForest.ScenePath;
        public const string Root = "Assets/_Project/Forest/Stage";
        public const string Output = Root + "/Generated";
        public const string GrassGroup = "Stage edge grass";
        public const string LightingGroup = "Stage lighting";
        public const string AtlasPath = Root + "/EdgeTufts.png";
        public const string VolumePath = Root + "/StageVolume.asset";
        public const string WarmupFolder = Root + "/Warmup";
        public const string BuildPath = "Builds/Phase3E-Stage/AIGC.exe";
        public const string TraceBuildPath = "Builds/Phase3E-Stage-Trace/AIGC.exe";
        /// <summary>
        /// Off on trial since 2026-12-23: the light of the blade left a patch on the road that looked like a reflection of
        /// the weapon. To bring it back, set this to true and install the lighting, or enable the Strike Light component of
        /// Stage lighting/Strike light in ForestHeroine.
        /// </summary>
        public static readonly bool StrikeLightOn = false;
        const float Lip = AstraForest.LedgeLip, Top = AstraForest.LedgeTop;
        // ForestEncounterTests' feet-line projection allows front foliage up to about 0.44 above the road and 0.22 above
        // the ledge at these depths. Keep a margin, so a landing foot is never hidden.
        public const float RoadCrown = 0.40f, LedgeCrown = 0.19f;

        [MenuItem("Tools/AIGC/Stage/Install stage passes")]
        static void InstallMenu()
        {
            if (EditorUtility.DisplayDialog("Stage", "Replace the Stage edge grass and Stage lighting groups in ForestHeroine?", "Install", "Cancel"))
                Install();
        }

        [MenuItem("Tools/AIGC/Stage/Build Windows player")]
        public static void Build() => Build(BuildPath, BuildOptions.None);

        /// <summary>
        /// Development player for <c>-benchmark-trace</c>, because Unity traces pipeline states only in development
        /// builds. Use it to refresh the collections in <see cref="WarmupFolder"/>, not to play.
        /// </summary>
        [MenuItem("Tools/AIGC/Stage/Build trace player (development)")]
        public static void BuildTrace() => Build(TraceBuildPath, BuildOptions.Development);

        static void Build(string path, BuildOptions options)
        {
            ProjectChecks.Run();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene))
                throw new InvalidOperationException($"{Scene} is missing. Run HeroineForest.Install first.");
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && s.path != Scene && s.path != HeroineForest.SourceScene && s.path != "Assets/_Project/Scenes/ForestEncounter.unity")
                .Select(s => s.path)
                .Prepend(Scene)
                .ToArray();
            WindowsBuild.BuildScenes(scenes, path, options);
        }

        public static void Install()
        {
            InstallEdgeGrass();
            InstallLighting();
        }

        public static void InstallEdgeGrass()
        {
            var scene = Open(out var scenery);
            var root = Replace(scenery, GrassGroup);
            ConfigureAtlas();
            var material = TuftMaterial();
            new Tufts(30521).Build(root, material);
            Save(scene, "edge grass");
        }

        public static void InstallLighting()
        {
            var scene = Open(out var scenery);
            var root = Replace(scenery, LightingGroup);
            var beam = Shaded("Moon shaft", "AIGC/Stage Beam");
            var room = scenery.parent.GetComponent<CombatRoom>()
                ?? throw new InvalidOperationException("ForestEncounter has no CombatRoom.");
            var stage = root.gameObject.AddComponent<StageLighting>();
            var added = new List<GameObject>();
            var random = new System.Random(4421);

            // The five canopy pools stay as authored. The pass gives them soft shadows at runtime and adds shafts.
            var pools = scenery.Find("Astra generated").GetComponentsInChildren<Light>(true)
                .Where(l => l.name == "Canopy opening").OrderBy(l => l.transform.position.x).ToArray();
            var shafts = Child(root, "Moon shafts");
            foreach (var pool in pools)
                Shaft(shafts, pool, beam, random, Ground(pool.transform.position.x + 1.6f), Output);
            added.Add(shafts.gameObject);
            added.Add(Campfire(root, random));

            var strike = Lamp(root, "Strike light", LightType.Point, new Color(1f, 0.85f, 0.62f), 0f, 4.5f,
                AdditionalLightsTier.Low, SoftShadowQuality.Medium);
            strike.shadows = LightShadows.None;
            var blade = strike.gameObject.AddComponent<StrikeLight>();
            blade.Player = room.Player;
            blade.enabled = StrikeLightOn;
            added.Add(strike.gameObject);

            var volume = new GameObject("Stage volume", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(root, false);
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = VolumeProfileAsset();
            added.Add(volume.gameObject);

            stage.Added = added.ToArray();
            stage.Shadowed = pools;
            stage.ShadowTier = (int)AdditionalLightsTier.Medium;
            stage.ShadowedGain = 1.3f;
            // The moon and rim lights dim a little, so the pools read as the brightest ground.
            stage.Dimmed = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true))
                .Where(l => l.type == LightType.Directional).ToArray();
            stage.DimmedGain = 0.85f;
            EditorUtility.SetDirty(stage);

            // Pipeline states traced in a benchmark run, created while the room loads. See game/README.md.
            root.gameObject.AddComponent<PipelineWarmup>().Collections = WarmupCollections();
            Save(scene, "lighting");
        }

        /// <summary>Traced collections in <see cref="WarmupFolder"/>, in name order. Empty until a trace is added.</summary>
        public static GraphicsStateCollection[] WarmupCollections() =>
            !AssetDatabase.IsValidFolder(WarmupFolder)
                ? Array.Empty<GraphicsStateCollection>()
                : System.IO.Directory.GetFiles(WarmupFolder, "*.graphicsstate")
                    .Select(p => p.Replace('\\', '/'))
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .Select(AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>)
                    .Where(c => c != null)
                    .ToArray();

        // ------------------------------------------------------------------------------------------------------------
        // Scene and assets

        static UnityEngine.SceneManagement.Scene Open(out Transform scenery)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new OperationCanceledException();
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            scenery = GameObject.Find("ForestEncounter/Scenery")?.transform
                ?? throw new InvalidOperationException($"{Scene} has no ForestEncounter/Scenery.");
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder(Root, "Generated");
            return scene;
        }

        static void Save(UnityEngine.SceneManagement.Scene scene, string pass)
        {
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {Scene}.");
            Debug.Log($"[Stage] ForestHeroine {pass} pass saved. Authored objects, other scenes and the build list preserved.");
        }

        static Transform Replace(Transform scenery, string group)
        {
            var previous = scenery.Find(group);
            if (previous)
                Object.DestroyImmediate(previous.gameObject);
            return Child(scenery, group);
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void ConfigureAtlas()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath)
                ?? throw new InvalidOperationException($"Missing {AtlasPath}. Run tools/pipeline/build_edge_tufts.py.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            // Keep the clumps as dense at game distance as up close. The material clips at the same value.
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.42f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (AssetDatabase.WriteImportSettingsIfDirty(AtlasPath))
                AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
        }

        static Material TuftMaterial()
        {
            // The Astra Fringe settings, with the clump atlas in place of the strip.
            var m = Shaded("Tufts", "AIGC/Astra Surface");
            m.EnableKeyword("_CUTOUT");
            m.DisableKeyword("_BARK");
            m.DisableKeyword("_ACTOR");
            m.SetFloat("_Cutout", 1);
            m.SetFloat("_Bark", 0);
            m.SetFloat("_Actor", 0);
            m.SetFloat("_Cull", 0);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            m.SetColor("_BaseColor", new Color(.84f, .96f, .93f));
            m.SetFloat("_Tiling", 1);
            m.SetFloat("_BumpScale", .32f);
            m.SetFloat("_Paint", .6f);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        static Material Shaded(string name, string shader)
        {
            string path = $"{Output}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var s = Shader.Find(shader) ?? throw new InvalidOperationException($"Shader {shader} not found.");
            if (!m)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != s)
                m.shader = s;
            return m;
        }

        enum AdditionalLightsTier { Low = 0, Medium = 1 }

        static Light Lamp(Transform parent, string name, LightType type, Color color, float intensity, float range,
            AdditionalLightsTier tier, SoftShadowQuality quality)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.renderMode = LightRenderMode.Auto;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.shadowNearPlane = 0.15f;
            // The pipeline default is the high tier. Smaller slices keep every shadowed light of the pass in the
            // 2048 atlas at once. The property setter only works in Play Mode, so write the serialized field.
            var data = light.gameObject.AddComponent<UniversalAdditionalLightData>();
            var serialized = new SerializedObject(data);
            serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = (int)tier;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            data.softShadowQuality = quality;
            return light;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T component))
                    return component;
                component = profile.Add<T>(true);
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }
            // Brighter light sources bloom, the painted distance softens, shadows cool and highlights warm. The playable
            // depth from the near sprays to the rear rocks stays sharp.
            var bloom = Get<Bloom>();
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.72f);
            var depth = Get<DepthOfField>();
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianStart.Override(30f);
            depth.gaussianEnd.Override(85f);
            depth.gaussianMaxRadius.Override(1.1f);
            depth.highQualitySampling.Override(true);
            var toning = Get<SplitToning>();
            toning.shadows.Override(new Color(0.40f, 0.49f, 0.61f));
            toning.highlights.Override(new Color(0.62f, 0.54f, 0.45f));
            toning.balance.Override(-18f);
            var color = Get<ColorAdjustments>();
            color.postExposure.Override(0.06f);
            color.contrast.Override(15f);
            color.saturation.Override(-3f);
            var vignette = Get<Vignette>();
            vignette.intensity.Override(0.33f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Lighting pass pieces

        static float Ground(float x) => x > Lip ? Top : 0f;

        // Two camera-facing shafts per pool, slanted along the light, plus slow dust inside the nearer one. Both stand
        // behind the action plane, so the fighters read against the light instead of under a haze.
        internal static void Shaft(Transform parent, Light pool, Material beam, System.Random random, float ground, string folder)
        {
            Vector3 dir = pool.transform.forward;
            Vector3 origin = pool.transform.position;
            float s = (origin.y - ground) / -dir.y;
            Vector3 foot = origin + dir * s;
            float slope = dir.x / -dir.y;
            var mesh = new AstraMesh();
            void Card(float z, float topWidth, float footWidth, float strength, float shift)
            {
                const int rows = 10;
                float height = 9.6f;
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows;
                    float y = ground + height * (1 - t);
                    float x = foot.x + shift - slope * height * (1 - t);
                    float half = Mathf.Lerp(topWidth, footWidth, t) * 0.5f;
                    var tint = new Color(1, 1, 1, strength);
                    int k = mesh.Point(new Vector3(x - half, y, z), 0, t, tint);
                    mesh.Point(new Vector3(x + half, y, z), 1, t, tint);
                    if (i > 0)
                        mesh.Quad(k - 2, k, k + 1, k - 1);
                }
            }
            Card(0.6f, 0.7f, 2.3f, 1f, 0f);
            Card(2.3f, 1.1f, 3.4f, 0.55f, 0.35f);
            var shaft = mesh.Save(parent, $"Moon shaft {foot.x:00.0}", beam, false, folder);
            shaft.receiveShadows = false;

            var dust = new GameObject("Dust", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            dust.transform.SetParent(shaft.transform, false);
            dust.transform.SetPositionAndRotation(new Vector3(foot.x - slope * 2.6f, ground + 2.6f, 0.7f),
                Quaternion.Euler(0f, 0f, Mathf.Atan(slope) * Mathf.Rad2Deg));
            Particles(dust, maxParticles: 40, seed: (uint)random.Next());
            var main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.036f);
            main.startColor = new Color(0.8f, 0.9f, 1f, 0.45f);
            var emission = dust.emission;
            emission.rateOverTime = 4.5f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.4f, 5f, 0.5f);
            var noise = dust.noise;
            noise.enabled = true;
            noise.strength = 0.09f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.05f;
            var velocity = dust.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.01f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.03f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            Fade(dust, 0.25f, 0.75f, Color.white, Color.white);
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow("Dust glow", 1.8f, 1.4f);
        }

        // A small camp at the start of the road, behind the action plane and outside the cleaver goblin's leash, so
        // its orange never competes with the raised cleaver. It sets warm light against the cool moon pools ahead.
        static GameObject Campfire(Transform parent, System.Random random)
        {
            float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var fire = Child(parent, "Campfire");
            fire.localPosition = new Vector3(6.2f, 0f, 2.3f);
            var astra = AstraForest.Output;
            var stones = new AstraMesh();
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2 / 10 + R(-.15f, .15f);
                Rock(stones, new Vector3(Mathf.Cos(a) * .48f, -.02f, Mathf.Sin(a) * .32f), R(.09f, .15f), R);
            }
            stones.Save(fire, "Campfire stones", AssetDatabase.LoadAssetAtPath<Material>($"{astra}/Scree.mat"), true, Output);
            var logs = new AstraMesh();
            var bark = new Color(.42f, .38f, .34f);
            logs.Limb(new Vector3(-.42f, .05f, -.12f), new Vector3(.08f, .2f, .02f), .065f, .045f, 7, bark);
            logs.Limb(new Vector3(.44f, .05f, -.08f), new Vector3(-.06f, .22f, .03f), .06f, .04f, 7, bark);
            logs.Limb(new Vector3(-.12f, .05f, .26f), new Vector3(.02f, .24f, -.04f), .055f, .04f, 7, bark);
            logs.Limb(new Vector3(.62f, .04f, .18f), new Vector3(1.25f, .07f, .34f), .085f, .075f, 8, bark * 1.3f);
            logs.Save(fire, "Campfire logs", AssetDatabase.LoadAssetAtPath<Material>($"{astra}/Trunks.mat"), true, Output);

            var bed = new AstraMesh();
            var ember = new Color(1f, .42f, .12f, 1f);
            int k = bed.Point(new Vector3(-.36f, -.04f, -.2f), 0, 0, ember);
            bed.Point(new Vector3(-.36f, .2f, -.2f), 0, 1, ember);
            bed.Point(new Vector3(.36f, .2f, -.2f), 1, 1, ember);
            bed.Point(new Vector3(.36f, -.04f, -.2f), 1, 0, ember);
            bed.Quad(k, k + 1, k + 2, k + 3);
            var embers = bed.Save(fire, "Ember bed", Glow("Ember bed glow", 1.5f, 1.4f), false, Output);
            embers.receiveShadows = false;

            var flames = new GameObject("Flames", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            flames.transform.SetParent(fire, false);
            flames.transform.localPosition = new Vector3(0f, .1f, -.05f);
            flames.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Particles(flames, maxParticles: 60, seed: (uint)random.Next());
            var main = flames.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, .85f);
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .22f);
            main.startColor = Color.white;
            var emission = flames.emission;
            emission.rateOverTime = 34f;
            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = .14f;
            var size = flames.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .2f));
            var noise = flames.noise;
            noise.enabled = true;
            noise.strength = .25f;
            noise.frequency = 1.4f;
            noise.scrollSpeed = .8f;
            var colors = flames.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, .9f, .62f), 0f), new GradientColorKey(new Color(1f, .52f, .15f), .35f),
                        new GradientColorKey(new Color(.75f, .17f, .04f), .7f), new GradientColorKey(new Color(.3f, .04f, 0f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .08f), new GradientAlphaKey(.7f, .45f), new GradientAlphaKey(0f, 1f) });
            colors.color = gradient;
            // Stretched along their rise, the flames read as tongues instead of a ball of light.
            var tongues = flames.GetComponent<ParticleSystemRenderer>();
            tongues.renderMode = ParticleSystemRenderMode.Stretch;
            tongues.lengthScale = 1.7f;
            tongues.velocityScale = .12f;
            tongues.sharedMaterial = Glow("Flame glow", 1.6f, 1.6f);

            var sparks = new GameObject("Embers", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            sparks.transform.SetParent(fire, false);
            sparks.transform.localPosition = new Vector3(0f, .2f, -.05f);
            sparks.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Particles(sparks, maxParticles: 30, seed: (uint)random.Next());
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .05f);
            main.startColor = new Color(1f, .6f, .25f, 1f);
            main.gravityModifier = -.03f;
            emission = sparks.emission;
            emission.rateOverTime = 7f;
            shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = .14f;
            noise = sparks.noise;
            noise.enabled = true;
            noise.strength = .45f;
            noise.frequency = .9f;
            noise.scrollSpeed = .6f;
            Fade(sparks, .05f, .55f, Color.white, new Color(1f, .4f, .2f));
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow("Ember glow", 3.2f, 2.2f);

            var light = Lamp(fire, "Fire light", LightType.Point, new Color(1f, .56f, .24f), 6.5f, 7.5f,
                AdditionalLightsTier.Low, SoftShadowQuality.Medium);
            light.transform.localPosition = new Vector3(0f, .75f, -.25f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .75f;
            var flicker = light.gameObject.AddComponent<FireFlicker>();
            flicker.Intensity = 6.5f;
            return fire.gameObject;
        }

        static void Rock(AstraMesh mesh, Vector3 p, float r, Func<float, float, float> R)
        {
            const int sides = 8;
            float height = r * R(.55f, 1f);
            for (int level = 0; level < 4; level++)
            {
                float radius = level == 3 ? 0 : r * (level == 2 ? .62f : 1);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * 2 * Mathf.PI / sides;
                    Vector3 offset = new(radius * Mathf.Cos(angle) * R(.8f, 1.15f), height * ((level - .6f) * .35f + R(-.09f, .09f)),
                        radius * Mathf.Sin(angle) * .8f);
                    if (level == 3)
                        offset = new Vector3(r * .15f, height * .85f, 0);
                    int k = mesh.Point(p + offset, 0, 0, new Color(.5f + .18f * level, .5f + .18f * level, .5f + .18f * level));
                    int next = i == sides - 1 ? k - sides + 1 : k + 1;
                    if (level > 0)
                        mesh.Quad(k - sides, k, next, next - sides);
                }
            }
        }

        internal static void Particles(ParticleSystem system, int maxParticles, uint seed)
        {
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            system.useAutoRandomSeed = false;
            system.randomSeed = seed;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal static void Fade(ParticleSystem system, float fadeIn, float fadeOut, Color start, Color end)
        {
            var colors = system.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOut), new GradientAlphaKey(0f, 1f) });
            colors.color = gradient;
        }

        static Material Glow(string name, float intensity, float core)
        {
            var m = Shaded(name, "AIGC/Stage Glow");
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Core", core);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Edge grass

        internal sealed class Tufts
        {
            // The atlas holds 4 x 2 cells of 512 px. Each clump fills 496 x 448 px from 8 px inside its cell.
            const float Aspect = 448f / 496f;
            // Low clumps end in a dome at this share of their height, so a card cut there shows no cut blades.
            const float LowTop = 0.74f;
            internal static readonly int[] Any = { 0, 1, 2, 3, 0, 2, 4, 5, 6, 7 }, Tall = { 0, 1, 2, 3 }, Low = { 4, 5, 6, 7 },
                Hanging = { 4, 5, 6, 7, 6, 1 }, Ivy = { 6, 7, 4, 6, 5 };
            readonly System.Random random;

            public Tufts(int seed) => random = new System.Random(seed);
            float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            internal struct Layer
            {
                public float Start, End;          // the clumps stay between these X values
                public Func<float, float> Depth;  // Z for a clump centred at X
                public float Surface;             // walking surface height
                public Vector2 Width;             // metres
                public Vector2 Step;              // advance between centres, as a share of the width
                public int[] Cells;
                public bool Crop;                 // cut low clumps at their dome
                public Vector2 Band;              // where the surface crosses a clump, as a share of its height
                public float MaxTop;              // highest vertex
                public float Dip;                 // a clump held under MaxTop stops up to this much lower
                public Vector2 Value;             // brightness at the top of a clump
                public float Foot;                // brightness at its foot, relative to the top
                public float Roll;                // degrees either way
            }

            public void Build(Transform root, Material material)
            {
                // Road lip: a row on the edge and a lower front row whose roots and ivy hang over the cut. The Astra strip
                // stays between them.
                var road = new AstraMesh();
                float RoadFront(float x) => AstraForest.Front(x, false);
                Lay(road, new Layer { Start = -3.5f, End = Lip - .12f, Depth = x => RoadFront(x) - R(.1f, .17f), Surface = 0,
                    Width = new(.78f, 1.12f), Step = new(.34f, .52f), Cells = Any, Band = new(.4f, .62f), MaxTop = RoadCrown,
                    Dip = .16f, Value = new(.88f, 1.08f), Foot = .42f, Roll = 4 });
                Lay(road, new Layer { Start = -3.5f, End = Lip - .12f, Depth = x => RoadFront(x) - R(.28f, .36f), Surface = 0,
                    Width = new(.6f, .95f), Step = new(.5f, .85f), Cells = Hanging, Band = new(.52f, .74f), MaxTop = RoadCrown,
                    Dip = .14f, Value = new(1f, 1.22f), Foot = .38f, Roll = 5 });
                road.Save(root, "Trail lip tufts", material, false, Output);

                // Ledge lip: low moss over the edge, kept flat so the platform top stays distinct, and ivy over the cliff.
                var ledge = new AstraMesh();
                float LedgeFront(float x) => AstraForest.Front(x, true);
                Lay(ledge, new Layer { Start = Lip + .04f, End = 46f, Depth = x => LedgeFront(x) - R(.08f, .15f), Surface = Top,
                    Width = new(.75f, 1.1f), Step = new(.34f, .5f), Cells = Low, Crop = true, Band = new(.4f, .56f),
                    MaxTop = Top + LedgeCrown, Dip = .09f, Value = new(.86f, 1.04f), Foot = .4f, Roll = 3 });
                Lay(ledge, new Layer { Start = Lip + .04f, End = 46f, Depth = x => LedgeFront(x) - R(.26f, .34f), Surface = Top,
                    Width = new(.6f, .95f), Step = new(.55f, .9f), Cells = Ivy, Crop = true, Band = new(.56f, .76f),
                    MaxTop = Top + LedgeCrown, Dip = .09f, Value = new(.98f, 1.18f), Foot = .36f, Roll = 4 });
                ledge.Save(root, "Ridge lip tufts", material, false, Output);

                // Rear edges: taller, darker clumps in front of the Astra strip. Their roots sink below the surface.
                var rear = new AstraMesh();
                Lay(rear, new Layer { Start = -3.5f, End = Lip + .1f, Depth = x => R(2.5f, 3f) + .2f * AstraForest.Wave(x + 3f),
                    Surface = 0, Width = new(.85f, 1.6f), Step = new(.45f, .8f), Cells = Tall, Band = new(.3f, .5f),
                    MaxTop = 99f, Value = new(.68f, .9f), Foot = .5f, Roll = 5 });
                Lay(rear, new Layer { Start = Lip + .2f, End = 46f, Depth = x => R(2.6f, 3.1f) + .2f * AstraForest.Wave(x + 3f),
                    Surface = Top, Width = new(.85f, 1.6f), Step = new(.45f, .8f), Cells = Tall, Band = new(.3f, .5f),
                    MaxTop = 99f, Value = new(.68f, .9f), Foot = .5f, Roll = 5 });
                rear.Save(root, "Rear tufts", material, false, Output);
            }

            internal void Lay(AstraMesh mesh, in Layer layer)
            {
                // The first clump sits at the start, so a row never opens with a gap.
                float x = layer.Start;
                while (true)
                {
                    float width = R(layer.Width.x, layer.Width.y);
                    // Rolled corners reach a little further than half the width.
                    float half = width * .5f + .06f;
                    if (layer.End - layer.Start < 2f * half)
                        return;
                    float centre = Mathf.Clamp(x, layer.Start + half, layer.End - half);
                    int cell = layer.Cells[random.Next(layer.Cells.Length)];
                    bool low = cell >= 4;
                    float crop = layer.Crop && low ? LowTop : 1f;
                    float height = width * Aspect;
                    float foot = layer.Surface - R(layer.Band.x, layer.Band.y) * height;
                    float value = R(layer.Value.x, layer.Value.y) * Mathf.Lerp(1f, AstraForest.Shade(centre), .45f);
                    var top = new Color(.84f, .99f, 1f) * value;
                    bool flip = random.NextDouble() < .5;
                    float roll = R(-layer.Roll, layer.Roll);
                    // A varied cap keeps the clumps held under MaxTop from lining up into a new straight crown.
                    float cap = layer.MaxTop - R(0f, layer.Dip);
                    Clump(mesh, new Vector3(centre, foot, layer.Depth(centre)), width, cell, flip, crop, roll, top,
                        top * layer.Foot, cap);
                    if (centre >= layer.End - half - .001f)
                        return;
                    x = centre + width * R(layer.Step.x, layer.Step.y);
                }
            }

            static void Clump(AstraMesh mesh, Vector3 foot, float width, int cell, bool flip, float crop, float roll,
                Color top, Color bottom, float maxTop)
            {
                float u0 = ((cell % 4) * 512 + 8) / 2048f, u1 = u0 + 496 / 2048f;
                float v0 = ((cell / 4) * 512 + 8) / 1024f, v1 = v0 + 448 / 1024f * crop;
                if (flip)
                    (u0, u1) = (u1, u0);
                float height = width * Aspect * crop;
                var spin = Quaternion.Euler(0f, 0f, roll);
                Vector3 bl = spin * new Vector3(-width / 2, 0), tl = spin * new Vector3(-width / 2, height);
                Vector3 tr = spin * new Vector3(width / 2, height), br = spin * new Vector3(width / 2, 0);
                float highest = foot.y + Mathf.Max(tl.y, tr.y);
                if (highest > maxTop)
                    foot.y -= highest - maxTop;
                int k = mesh.Point(foot + bl, u0, v0, bottom);
                mesh.Point(foot + tl, u0, v1, top);
                mesh.Point(foot + tr, u1, v1, top);
                mesh.Point(foot + br, u1, v0, bottom);
                mesh.Quad(k, k + 1, k + 2, k + 3);
            }
        }
    }
}
