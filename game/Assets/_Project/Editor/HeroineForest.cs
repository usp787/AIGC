using System;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Isolated Phase 3D heroine integration and Windows build entry.
    /// Configures Heroine.fbx + UV-mapped sRGB/Linear textures + AIGC/Heroine Surface materials under
    /// Assets/_Project/Forest/Heroine/, builds Heroine.prefab (heroine looks only, so legacy PlayerPrefs cannot restore
    /// Knight/Duelist; see <see cref="LookOrder"/>), seeds ForestHeroine.unity once from the saved ForestAstra.unity without touching existing
    /// scenes, prefabs, Astra/Generated assets or EditorBuildSettings, and builds Builds/Phase3D-Heroine/AIGC.exe.
    /// </summary>
    public static class HeroineForest
    {
        public const string SourceScene = "Assets/_Project/Scenes/ForestAstra.unity";
        public const string ScenePath = "Assets/_Project/Scenes/ForestHeroine.unity";
        public const string RootFolder = "Assets/_Project/Forest/Heroine";
        public const string ModelPath = RootFolder + "/Models/Heroine.fbx";
        public const string TexturesFolder = RootFolder + "/Textures";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string ShaderPath = RootFolder + "/HeroineSurface.shader";
        public const string PrefabPath = RootFolder + "/Heroine.prefab";
        public const string SourceHunterPrefab = "Assets/_Project/Forest/Prefabs/Hunter.prefab";
        public const string TrailMaterialPath = "Assets/_Project/Forest/Materials/Trail.mat";
        public const string LookName = "Princess (Phase 3D)";

        /// <summary>
        /// Every heroine look in the order of the pause menu's Hunter option. The first one installed is the default.
        /// </summary>
        public static readonly string[] LookOrder =
            { HeroineDrawnFace.LookName, HeroineIllustrated.LookName, HeroineSculpt.LookName, LookName };

        private struct MatSpec
        {
            public string Name;
            public float Smoothness;
            public float Metallic;
            public float BumpScale;
            public float Paint;
            public float Rim;
        }

        private static readonly MatSpec[] Specs =
        {
            new() { Name = "HeroineQuilt",        Smoothness = 0.12f, Metallic = 0.00f, BumpScale = 0.72f, Paint = 0.34f, Rim = 0.40f },
            new() { Name = "HeroineMantle",       Smoothness = 0.10f, Metallic = 0.00f, BumpScale = 0.65f, Paint = 0.36f, Rim = 0.45f },
            new() { Name = "HeroineHeadHair",     Smoothness = 0.18f, Metallic = 0.00f, BumpScale = 0.45f, Paint = 0.32f, Rim = 0.42f },
            new() { Name = "HeroineClothLeather", Smoothness = 0.22f, Metallic = 0.00f, BumpScale = 0.60f, Paint = 0.34f, Rim = 0.40f },
            new() { Name = "HeroineMetal",        Smoothness = 0.56f, Metallic = 0.72f, BumpScale = 0.55f, Paint = 0.24f, Rim = 0.55f },
        };

        [MenuItem("Tools/AIGC/Heroine/Install Heroine Forest")]
        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureTextures();
            var mats = BuildMaterials();
            ConfigureModelAndRemap(mats);
            var heroinePrefab = BuildHeroinePrefab();
            InstallScene(heroinePrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Heroine] Installed Heroine assets, prefab and ForestHeroine.unity. Existing scenes, prefabs and build list preserved.");
        }

        [MenuItem("Tools/AIGC/Heroine/Refresh Heroine Assets Only")]
        public static void RefreshAssetsOnly()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureTextures();
            var mats = BuildMaterials();
            ConfigureModelAndRemap(mats);
            BuildHeroinePrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[Heroine] Refreshed Heroine textures, materials, model remap and Heroine.prefab.");
        }

        [MenuItem("Tools/AIGC/Heroine/Build Windows player")]
        public static void Build()
        {
            ProjectChecks.Run();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException($"{ScenePath} is missing. Run HeroineForest.Install first.");

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && s.path != ScenePath && s.path != SourceScene && s.path != "Assets/_Project/Scenes/ForestEncounter.unity")
                .Select(s => s.path)
                .Prepend(ScenePath)
                .ToArray();

            WindowsBuild.BuildScenes(scenes, "Builds/Phase3D-Heroine/AIGC.exe");
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }

        private static void ConfigureTextures()
        {
            foreach (var spec in Specs)
            {
                ConfigureTexture($"{TexturesFolder}/{spec.Name}_Albedo.png", isNormal: false);
                ConfigureTexture($"{TexturesFolder}/{spec.Name}_Normal.png", isNormal: true);
            }
        }

        private static void ConfigureTexture(string path, bool isNormal)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException($"Missing texture: {path}");

            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 1024;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static Material[] BuildMaterials()
        {
            EnsureFolder(RootFolder, "Materials");
            var shader = Shader.Find("AIGC/Heroine Surface") ?? AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
                throw new InvalidOperationException($"Shader AIGC/Heroine Surface not found at {ShaderPath}");

            var created = new Material[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                string matPath = $"{MaterialsFolder}/{spec.Name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader) { name = spec.Name };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else if (mat.shader != shader)
                {
                    mat.shader = shader;
                }

                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/{spec.Name}_Albedo.png")
                    ?? throw new InvalidOperationException($"Missing albedo texture for {spec.Name}");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/{spec.Name}_Normal.png")
                    ?? throw new InvalidOperationException($"Missing normal texture for {spec.Name}");

                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_BumpMap", normal);
                // Default 0.96 tint lets CombatFeedback's Color.white (1,1,1) hit-flash trigger cleanly in the shader.
                mat.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f, 1f));
                mat.SetFloat("_BumpScale", spec.BumpScale);
                mat.SetFloat("_Smoothness", spec.Smoothness);
                mat.SetFloat("_Metallic", spec.Metallic);
                mat.SetFloat("_Paint", spec.Paint);
                mat.SetFloat("_RimStrength", spec.Rim);
                mat.SetFloat("_Cull", 2f);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                created[i] = mat;
            }
            return created;
        }

        private static void ConfigureModelAndRemap(Material[] mats)
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException($"Missing model: {ModelPath}");

            ForestModelImport.Configure(importer);
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            foreach (var mat in mats)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), mat.name), mat);

            importer.SaveAndReimport();
        }

        private static GameObject BuildHeroinePrefab()
        {
            var hunterSrc = AssetDatabase.LoadAssetAtPath<GameObject>(SourceHunterPrefab)
                ?? throw new InvalidOperationException($"Missing source prefab: {SourceHunterPrefab}");
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                ?? throw new InvalidOperationException($"Missing model asset: {ModelPath}");
            var trailMat = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath)
                ?? throw new InvalidOperationException($"Missing trail material: {TrailMaterialPath}");

            // Build a clean standalone Heroine prefab matching Hunter.prefab's exact gameplay components, capsule,
            // hurtbox, motor, combat, health and feedback while swapping only the Visual model to Heroine.fbx.
            var root = (GameObject)PrefabUtility.InstantiatePrefab(hunterSrc);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "Heroine";

            var visual = root.transform.Find("Visual")
                ?? throw new InvalidOperationException("Hunter prefab has no Visual child.");

            for (int i = visual.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(visual.GetChild(i).gameObject);

            var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, visual);
            modelInstance.name = "Heroine";
            modelInstance.transform.localPosition = new Vector3(0f, -0.82f, 0f);
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            var trailObj = new GameObject("Blade trail", typeof(MeshFilter), typeof(MeshRenderer), typeof(BladeTrail));
            trailObj.transform.SetParent(modelInstance.transform, false);
            var trailRenderer = trailObj.GetComponent<MeshRenderer>();
            trailRenderer.sharedMaterial = trailMat;
            trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            trailRenderer.receiveShadows = false;
            var trail = trailObj.GetComponent<BladeTrail>();

            var poser = visual.GetComponent<HunterPoser>();
            poser.Model = modelInstance.transform;
            poser.Trail = trail;

            // Heroine looks only, so PlayerPrefs from Knight/Duelist can never override her, without erasing PlayerPrefs.
            var look = visual.GetComponent<HunterLook>();
            if (look == null)
                look = visual.gameObject.AddComponent<HunterLook>();
            look.Poser = poser;
            look.Looks = new[]
            {
                new HunterLook.Look { Name = LookName, Model = modelInstance.transform, Trail = trail }
            };
            // The skinned looks join when their assets are installed. LookOrder decides which one is the default.
            if (HeroineSculpt.Available)
            {
                HeroineSculpt.ConfigureImports();
                HeroineSculpt.BuildMaterial();
                HeroineSculpt.AddLook(visual);
                if (HeroineIllustrated.Available)
                {
                    HeroineIllustrated.ConfigureImports();
                    HeroineIllustrated.BuildMaterials();
                    HeroineIllustrated.AddLook(visual);
                    if (HeroineDrawnFace.Available)
                    {
                        HeroineDrawnFace.ConfigureImports();
                        HeroineDrawnFace.BuildMaterials();
                        HeroineDrawnFace.AddLook(visual);
                    }
                }
            }

            var feedback = root.GetComponent<CombatFeedback>();
            feedback.VisualRoot = visual;
            feedback.TintTargets = Array.Empty<Renderer>();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        /// <summary>
        /// Adds a look to the heroine, or replaces the one with its name. Installing one look alone keeps the order and
        /// the default of <see cref="LookOrder"/>: the first look is active and bound to the poser.
        /// </summary>
        internal static void RegisterLook(Transform visual, HunterLook.Look added)
        {
            var poser = visual.GetComponent<HunterPoser>()
                ?? throw new InvalidOperationException("The heroine Visual has no HunterPoser.");
            var look = visual.GetComponent<HunterLook>()
                ?? throw new InvalidOperationException("The heroine Visual has no HunterLook.");
            look.Looks = look.Looks.Where(l => l.Name != added.Name && l.Model != null).Append(added)
                .OrderBy(l => Array.IndexOf(LookOrder, l.Name)).ToArray();
            for (int i = 0; i < look.Looks.Length; i++)
                look.Looks[i].Model.gameObject.SetActive(i == 0);
            poser.Model = look.Looks[0].Model;
            poser.Trail = look.Looks[0].Trail;
        }

        private static void InstallScene(GameObject heroinePrefab)
        {
            bool seed = !AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (seed && !AssetDatabase.CopyAsset(SourceScene, ScenePath))
                throw new InvalidOperationException($"Could not copy {SourceScene} to {ScenePath}.");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var room = Object.FindAnyObjectByType<CombatRoom>()
                ?? throw new InvalidOperationException($"{ScenePath} has no CombatRoom.");

            var oldPlayer = room.Player;
            if (oldPlayer == null)
                throw new InvalidOperationException($"{ScenePath} CombatRoom has no Player.");

            var oldHealth = oldPlayer.Health;
            var oldTransform = oldPlayer.transform;
            var parent = oldTransform.parent;
            var pos = oldTransform.position;
            var rot = oldTransform.rotation;
            int sibling = oldTransform.GetSiblingIndex();

            // Replace the player instance only if it isn't already Heroine.prefab.
            var existingSource = PrefabUtility.GetCorrespondingObjectFromSource(oldPlayer.gameObject);
            GameObject newPlayerObj;
            if (existingSource == heroinePrefab)
            {
                newPlayerObj = oldPlayer.gameObject;
            }
            else
            {
                newPlayerObj = (GameObject)PrefabUtility.InstantiatePrefab(heroinePrefab, parent);
                newPlayerObj.name = "Heroine";
                newPlayerObj.transform.SetPositionAndRotation(pos, rot);
                newPlayerObj.transform.SetSiblingIndex(sibling);
                Object.DestroyImmediate(oldPlayer.gameObject);
            }

            var newCombat = newPlayerObj.GetComponent<PlayerCombat>();
            var newHealth = newPlayerObj.GetComponent<Health>();
            room.Player = newCombat;
            EditorUtility.SetDirty(room);

            // Rewire Cinemachine camera tracking target.
            foreach (var cam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            {
                if (cam.Target.TrackingTarget == null || cam.Target.TrackingTarget == oldTransform)
                {
                    var target = cam.Target;
                    target.TrackingTarget = newPlayerObj.transform;
                    cam.Target = target;
                    EditorUtility.SetDirty(cam);
                }
            }

            // Rewire AstraGrounding contact shadow slots (road & ledge) so soft grounding follows the heroine.
            var allBodies = Object.FindObjectsByType<Health>(FindObjectsInactive.Include);
            var orderedBodies = allBodies.OrderBy(h => h == newHealth ? 0 : 1).ToArray();
            foreach (var grounding in Object.FindObjectsByType<AstraGrounding>(FindObjectsInactive.Include))
            {
                grounding.Bodies = orderedBodies;
                EditorUtility.SetDirty(grounding);
            }

            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Failed to save {ScenePath}.");
        }
    }
}
