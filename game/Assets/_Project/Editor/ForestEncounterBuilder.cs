using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace AIGC.Editor
{
    /// <summary>
    /// One-time scaffolding for the Phase 3A forest encounter. It writes only to Assets/_Project/Forest (materials,
    /// prefabs, meshes, the volume profile and model import remaps) and to the ForestEncounter scene, then appends
    /// that scene to the end of the build list. Existing build entries, the startup scene, CombatRoom, FirstRoom
    /// and the shared materials are left alone. Reseeding overwrites manual edits to the scene and the Forest
    /// prefabs, so treat the saved scene as the editable source once it exists.
    /// </summary>
    public static class ForestEncounterBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/ForestEncounter.unity";
        private const string Root = "Assets/_Project/Forest";
        private const string MaterialDir = Root + "/Materials";
        private const string PrefabDir = Root + "/Prefabs";
        private const string PropDir = PrefabDir + "/Props";
        private const string MeshDir = Root + "/Meshes";
        private const string ModelDir = Root + "/Models";

        // Gameplay layout. The road top is Y = 0 and the walkable room spans X 0 to 40.
        public const float RoomWidth = 40f;
        public const float LedgeLeft = 26.5f;
        public const float LedgeTop = 1.9f;
        public const float SpawnX = 3f;
        // Close enough to the lip that a shot clamped to the 35 degree aim limit clears it toward any road position.
        public const float ArcherX = 28.2f;
        // A knocked archer stays on the ledge, clear of the lip and short of the exit lantern.
        public static readonly Vector2 ArcherLeash = new(LedgeLeft + 0.5f, 37f);
        // Slower and rarer arrows than the Phase 2 sentry's 7 units/s every 2 s.
        public const float ArrowSpeed = 4.5f;
        public const float ArcherCooldown = 2.5f;
        // Perspective camera that keeps the Phase 2 framing on the gameplay plane: 10.2 units tall at Z = 0, measured
        // where the view centre meets the plane.
        public const float CameraDistance = 20f;
        public const float CameraPitch = 5f;
        public static float FieldOfView =>
            2f * Mathf.Atan(5.1f * Mathf.Cos(CameraPitch * Mathf.Deg2Rad) / CameraDistance) * Mathf.Rad2Deg;

        private static readonly Color FogColor = new(0.38f, 0.46f, 0.52f);
        private static readonly Dictionary<string, Material> Materials = new();
        // The Phase 3B characters carry the authoring agent's name ("Opus" / "Neon") so versions stay distinguishable.
        private static readonly string[] ModelNames =
            { "KnightOpus", "DuelistOpus", "GoblinBladeOpus", "GoblinBladeNeon", "GoblinArcherOpus", "Arrow", "ForestProps" };
        // Hunter looks by display name and model. The first is the default and the one the scene is authored with.
        private static readonly (string Name, string Model)[] HunterLooks =
            { ("Knight (Opus)", "KnightOpus"), ("Duelist (Opus)", "DuelistOpus") };
        private const string BladeModel = "GoblinBladeNeon";
        private const string ArcherModel = "GoblinArcherOpus";
        private static readonly Vector3 HunterModelOffset = new(0f, -0.82f, 0f);
        private static readonly Vector3 BladeModelOffset = new(0f, -0.7f, 0f);
        private static readonly string[] ArcherTinted = { "Bow", "BowLimb.Upper", "BowLimb.Lower", "String.Upper", "String.Lower", "NockedArrow" };
        private static readonly HashSet<string> CharacterMaterialNames = new(StringComparer.Ordinal)
        {
            "Trousers", "Leather", "Boot", "Brass", "Steel",
            "KnightSteel", "KnightVisor", "KnightFur", "KnightSurcoat", "KnightSleeve", "Vermilion",
            "DuelistCoat", "DuelistLining", "DuelistCapelet", "DuelistHat", "DuelistFeather", "DuelistSkin", "DuelistHair",
            "GoblinOlive", "GoblinWrap", "GoblinStrap", "Iron", "IronEdge", "Bow", "String"
        };
        private static Random rng;
        private static bool keepExistingMaterials;
        private static HashSet<string> overwriteMaterials;

        [MenuItem("Tools/AIGC/Forest/Reseed Forest Encounter (overwrites)")]
        public static void ReseedFromMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Reseed forest encounter",
                    "This overwrites ForestEncounter.unity and the Forest prefabs, discarding manual edits to them.", "Reseed", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Reseed();
        }

        /// <summary>Batch entry point. Deliberately overwrites the scene and Forest prefabs.</summary>
        public static void Reseed()
        {
            rng = new Random(20261218);
            EnsureFolders();
            CreateMaterials();
            foreach (var model in ModelNames)
                Remap($"{ModelDir}/{model}.fbx");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arrow = SavePrefab(BuildArrow(), PrefabDir);
            var hunter = SavePrefab(BuildHunter(), PrefabDir);
            var blade = SavePrefab(BuildGoblinBlade(), PrefabDir);
            var archer = SavePrefab(BuildGoblinArcher(arrow), PrefabDir);
            var props = BuildProps();
            BuildScene(hunter, blade, archer, props);
            PlaceFirstInBuildList();
            Debug.Log($"[AIGC] Seeded {ScenePath}. Build scenes: " +
                      string.Join(", ", EditorBuildSettings.scenes.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))));
        }

        /// <summary>
        /// Non-destructive batch entry point for re-exported Blender models. Creates any Forest material that is still
        /// missing and points every model's material slots at the project materials. Existing materials, prefabs, the
        /// scene and the build list are left untouched.
        /// </summary>
        [MenuItem("Tools/AIGC/Forest/Refresh Model Materials")]
        public static void RefreshModelMaterials()
        {
            keepExistingMaterials = true;
            try
            {
                EnsureFolders();
                CreateMaterials();
                foreach (var model in ModelNames)
                    Remap($"{ModelDir}/{model}.fbx");
            }
            finally
            {
                keepExistingMaterials = false;
            }
            Debug.Log("[AIGC] Forest model materials refreshed.");
        }

        /// <summary>
        /// Non-destructive batch entry point for character material tuning. Updates only the character materials in
        /// <see cref="CharacterMaterialNames"/> to match the builder definitions, creates any missing Forest material
        /// and remaps model slots. Environment materials, GoblinEye, Bone, Flint, prefabs, the scene and the build
        /// list are left untouched.
        /// </summary>
        [MenuItem("Tools/AIGC/Forest/Apply Character Materials")]
        public static void ApplyCharacterMaterials()
        {
            keepExistingMaterials = true;
            overwriteMaterials = CharacterMaterialNames;
            try
            {
                EnsureFolders();
                CreateMaterials();
                foreach (var model in ModelNames)
                    Remap($"{ModelDir}/{model}.fbx");
            }
            finally
            {
                keepExistingMaterials = false;
                overwriteMaterials = null;
            }
            Debug.Log("[AIGC] Forest character materials updated.");
        }

        /// <summary>
        /// Non-destructive batch entry point for the Neon melee goblin model. Refreshes model materials and remaps,
        /// then swaps only GoblinBlade.prefab to <see cref="BladeModel"/> and rewires its poser, blade trail and
        /// weapon tint targets. Hunter, GoblinArcher, the scene and the build list are left untouched.
        /// </summary>
        [MenuItem("Tools/AIGC/Forest/Install Neon Blade Model")]
        public static void InstallNeonBladeModel()
        {
            RefreshModelMaterials();
            EditPrefab("GoblinBlade", root =>
            {
                var visual = root.transform.Find("Visual");
                RemoveModels(visual);
                var model = AddModel(BladeModel, visual, BladeModelOffset);
                var poser = visual.GetComponent<GoblinBladePoser>();
                poser.Model = model;
                poser.Trail = AddTrail(model);
                root.GetComponent<CombatFeedback>().TintTargets = Tinted(model, "Cleaver");
            });
            Debug.Log($"[AIGC] {BladeModel} installed in GoblinBlade.prefab.");
        }

        /// <summary>
        /// Non-destructive batch entry point for the Phase 3B Opus character models. Refreshes the model materials,
        /// then replaces the model children of the Hunter, GoblinBlade and GoblinArcher prefabs and rewires their
        /// posers, blade trails, weapon tints and the hunter's looks. Gameplay components, colliders, the scene, its
        /// overrides on the prefab roots and the build list are left untouched. Running it again gives the same result.
        /// </summary>
        [MenuItem("Tools/AIGC/Forest/Install Opus Character Models")]
        public static void InstallOpusCharacters()
        {
            RefreshModelMaterials();
            EditPrefab("Hunter", root =>
            {
                var visual = root.transform.Find("Visual");
                RemoveModels(visual);
                AddHunterLooks(visual, visual.GetComponent<HunterPoser>());
            });
            EditPrefab("GoblinBlade", root =>
            {
                var visual = root.transform.Find("Visual");
                RemoveModels(visual);
                var model = AddModel(BladeModel, visual, BladeModelOffset);
                var poser = visual.GetComponent<GoblinBladePoser>();
                poser.Model = model;
                poser.Trail = AddTrail(model);
                root.GetComponent<CombatFeedback>().TintTargets = Tinted(model, "Cleaver");
            });
            EditPrefab("GoblinArcher", root =>
            {
                var visual = root.transform.Find("Visual");
                RemoveModels(visual);
                var model = AddModel(ArcherModel, visual, Vector3.zero);
                visual.GetComponent<GoblinArcherPoser>().Model = model;
                root.GetComponent<CombatFeedback>().TintTargets = Tinted(model, ArcherTinted);
            });
            Debug.Log("[AIGC] Opus character models installed in the Hunter, GoblinBlade and GoblinArcher prefabs.");
        }

        private static void EditPrefab(string name, Action<GameObject> edit)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Deletes the imported models under a visual. Their blade trails go with them.</summary>
        private static void RemoveModels(Transform visual)
        {
            foreach (var child in visual.Cast<Transform>().ToArray())
            {
                if (child.name.StartsWith("Model", StringComparison.Ordinal))
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        /// <summary>Batch entry point: reseed, then run the project checks.</summary>
        public static void ReseedAndCheck()
        {
            Reseed();
            ProjectChecks.Run();
        }

        private static void EnsureFolders()
        {
            foreach (var path in new[] { Root, MaterialDir, PrefabDir, PropDir, MeshDir })
            {
                if (AssetDatabase.IsValidFolder(path))
                    continue;
                int split = path.LastIndexOf('/');
                AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
            }
        }

        // ----------------------------------------------------------------------------------------------------------
        // Materials and model import

        private static void CreateMaterials()
        {
            Materials.Clear();
            void Lit(string name, float r, float g, float b, float smooth = 0.2f, float metal = 0f, Color? emission = null) =>
                Materials[name] = LitMaterial(name, new Color(r, g, b), smooth, metal, emission);

            Lit("Coat", 0.17f, 0.19f, 0.29f, 0.25f);
            Lit("Lining", 0.52f, 0.09f, 0.08f, 0.3f);
            Lit("Trousers", 0.12f, 0.12f, 0.13f, 0.06f);
            Lit("Leather", 0.34f, 0.2f, 0.12f, 0.26f);
            Lit("Boot", 0.22f, 0.13f, 0.08f, 0.24f);
            Lit("Brass", 0.88f, 0.66f, 0.28f, 0.62f, 0.65f);
            Lit("Scarf", 0.74f, 0.13f, 0.09f, 0.25f);
            Lit("Cuff", 0.62f, 0.15f, 0.11f, 0.25f);
            Lit("Hat", 0.19f, 0.17f, 0.26f);
            Lit("Shade", 0.13f, 0.09f, 0.08f, 0.15f);
            Lit("Hair", 0.08f, 0.06f, 0.05f);
            Lit("Steel", 0.88f, 0.87f, 0.84f, 0.8f, 0.72f);
            // Phase 3B knight, tuned for the cool moonlight in ForestEncounter: warm-neutral forged steel counteracts
            // the blue sky light, while matte cloth and fur separate cleanly from the armour plates.
            Lit("KnightSteel", 0.5f, 0.49f, 0.46f, 0.56f, 0.58f);
            Lit("KnightVisor", 0.025f, 0.025f, 0.03f, 0.05f);
            Lit("KnightFur", 0.42f, 0.33f, 0.25f, 0.02f);
            Lit("KnightSurcoat", 0.19f, 0.28f, 0.31f, 0.06f);
            Lit("KnightSleeve", 0.19f, 0.18f, 0.17f, 0.05f);
            Lit("Vermilion", 0.72f, 0.2f, 0.14f, 0.09f);
            // Phase 3B duelist and goblins, tuned for matte cloth/skin separation and crisp silhouette contrast against
            // the misty forest backdrop.
            Lit("DuelistCoat", 0.82f, 0.75f, 0.61f, 0.06f);
            Lit("DuelistLining", 0.54f, 0.36f, 0.22f, 0.07f);
            Lit("DuelistCapelet", 0.38f, 0.23f, 0.15f, 0.1f);
            Lit("DuelistHat", 0.12f, 0.12f, 0.14f, 0.05f);
            Lit("DuelistFeather", 0.84f, 0.8f, 0.75f, 0.04f);
            Lit("DuelistSkin", 0.8f, 0.62f, 0.49f, 0.14f);
            Lit("DuelistHair", 0.26f, 0.16f, 0.11f, 0.24f);
            Lit("GoblinOlive", 0.45f, 0.52f, 0.28f, 0.16f);
            Lit("GoblinWrap", 0.49f, 0.41f, 0.3f, 0.04f);
            Lit("GoblinStrap", 0.23f, 0.15f, 0.1f, 0.24f);
            // GoblinSkin, GoblinRag, GoblinLeather and Hood dressed the Phase 3A goblins; the Opus goblins share the rest.
            Lit("GoblinSkin", 0.42f, 0.5f, 0.3f, 0.3f);
            Lit("GoblinRag", 0.4f, 0.28f, 0.17f, 0.15f);
            Lit("GoblinLeather", 0.25f, 0.17f, 0.11f, 0.3f);
            Lit("GoblinEye", 1f, 0.82f, 0.25f, 0.5f, 0f, new Color(0.9f, 0.65f, 0.15f));
            Lit("Iron", 0.26f, 0.26f, 0.27f, 0.36f, 0.55f);
            Lit("IronEdge", 0.9f, 0.9f, 0.88f, 0.82f, 0.72f);
            Lit("Hood", 0.28f, 0.25f, 0.17f, 0.15f);
            Lit("Bow", 0.4f, 0.24f, 0.12f, 0.2f);
            Lit("String", 0.88f, 0.84f, 0.72f, 0.08f);
            Lit("Fletch", 0.78f, 0.18f, 0.13f);
            // A slight glow keeps the bone arrow readable on its unlit side and against dark trunks.
            Lit("Bone", 0.93f, 0.9f, 0.82f, 0.35f, 0f, new Color(0.2f, 0.19f, 0.16f));
            // Knapped stone arrowhead, a warm grey with a waxy sheen so its facets catch the light.
            Lit("Flint", 0.37f, 0.34f, 0.31f, 0.45f);
            Lit("Bark", 0.27f, 0.19f, 0.14f, 0.1f);
            Lit("BarkDark", 0.1f, 0.08f, 0.07f, 0.1f);
            Lit("Needles", 0.12f, 0.21f, 0.17f, 0.1f);
            Lit("Rock", 0.34f, 0.36f, 0.36f, 0.15f);
            Lit("Moss", 0.27f, 0.36f, 0.17f, 0.1f);
            Lit("Grass", 0.3f, 0.4f, 0.18f, 0.1f);
            Lit("Root", 0.28f, 0.2f, 0.13f, 0.1f);
            Lit("Ceramic", 0.82f, 0.84f, 0.84f, 0.55f);
            Lit("Rope", 0.5f, 0.41f, 0.28f, 0.1f);
            Lit("LanternIron", 0.12f, 0.11f, 0.1f, 0.4f, 0.3f);
            Lit("Dirt", 0.42f, 0.32f, 0.22f, 0.08f);
            Lit("Soil", 0.18f, 0.13f, 0.1f, 0.05f);
            Lit("ForestFloor", 0.16f, 0.19f, 0.12f, 0.05f);
            Lit("LedgeCore", 0.22f, 0.23f, 0.22f, 0.1f);
            Lit("RockShade", 0.2f, 0.19f, 0.18f, 0.1f);
            Lit("MossLip", 0.36f, 0.46f, 0.2f, 0.1f);
            Lit("LanternGlassDim", 0.15f, 0.13f, 0.1f, 0.6f);
            Lit("LanternGlassLit", 1f, 0.75f, 0.4f, 0.6f, 0f, new Color(1f, 0.62f, 0.25f) * 3f);

            Materials["Trail"] = UnlitMaterial("Trail", Color.white, true);
            Materials["MistNear"] = UnlitMaterial("MistNear", new Color(0.56f, 0.65f, 0.71f, 0.14f), true);
            Materials["MistMid"] = UnlitMaterial("MistMid", new Color(0.56f, 0.65f, 0.71f, 0.2f), true);
            Materials["MistFar"] = UnlitMaterial("MistFar", new Color(0.56f, 0.65f, 0.71f, 0.26f), true);
            Materials["MistGround"] = UnlitMaterial("MistGround", new Color(0.62f, 0.7f, 0.75f, 0.4f), true);
            Materials["Sky"] = UnlitMaterial("Sky", Color.white, false);
            // Save only this builder's assets. A project-wide save would also write unrelated assets that Unity
            // upgraded or revalidated on load, such as the URP assets.
            foreach (var material in Materials.Values)
                AssetDatabase.SaveAssetIfDirty(material);
        }

        /// <summary>
        /// Loads or creates a Forest material. Returns false for an existing material that must keep its settings,
        /// which is the case during <see cref="RefreshModelMaterials"/>.
        /// </summary>
        private static bool LoadOrCreate(string name, Shader shader, out Material material)
        {
            string path = $"{MaterialDir}/{name}.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
                return true;
            }
            if (keepExistingMaterials && (overwriteMaterials == null || !overwriteMaterials.Contains(name)))
                return false;
            if (material.shader != shader)
                material.shader = shader;
            return true;
        }

        private static Material LitMaterial(string name, Color color, float smooth, float metal, Color? emission)
        {
            if (!LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Lit"), out var material))
                return material;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smooth);
            material.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>URP Particles/Unlit, which multiplies vertex colours. Used for mist, sky and trails. Ignores fog.</summary>
        private static Material UnlitMaterial(string name, Color color, bool transparent)
        {
            if (!LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Particles/Unlit"), out var material))
                return material;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_Blend", 0f);
            if (transparent)
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Opaque");
                material.renderQueue = (int)RenderQueue.Geometry;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Points the Blender material slots of a model at the project materials with the same names.</summary>
        private static void Remap(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ??
                           throw new InvalidOperationException($"Missing model {path}. Run its art/blender script (phase3b_opus_*.py or phase3a_blockout.py).");
            if (importer.importSettingsMissing || !importer.bakeAxisConversion)
                ForestModelImport.Configure(importer);
            var existing = importer.GetExternalObjectMap();
            bool changed = false;
            foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToArray())
            {
                if (!Materials.TryGetValue(embedded, out var target))
                    throw new InvalidOperationException($"{path} uses material {embedded}, which has no project material.");
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded);
                if (existing.TryGetValue(id, out var current) && current == target)
                    continue;
                importer.AddRemap(id, target);
                changed = true;
            }
            if (changed)
                importer.SaveAndReimport();
        }

        private static GameObject Model(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{name}.fbx") ?? throw new InvalidOperationException($"Missing {name}.fbx");

        // ----------------------------------------------------------------------------------------------------------
        // Prefabs

        private static GameObject SavePrefab(GameObject root, string folder)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Transform AddModel(string model, Transform parent, Vector3 position, string name = "Model")
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Model(model), parent);
            instance.name = name;
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            return instance.transform;
        }

        private static BladeTrail AddTrail(Transform model)
        {
            var go = Node("Blade trail", model, Vector3.zero);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials["Trail"];
            return go.AddComponent<BladeTrail>();
        }

        private static Renderer[] Tinted(Transform model, params string[] names) =>
            model.GetComponentsInChildren<Renderer>(true).Where(r => names.Contains(r.name)).ToArray();

        /// <summary>
        /// Adds every hunter look under the visual, each with its own blade trail. Only the first is active and bound to
        /// the poser; <see cref="HunterLook"/> switches at runtime.
        /// </summary>
        private static void AddHunterLooks(Transform visual, HunterPoser poser)
        {
            var looks = visual.GetComponent<HunterLook>();
            if (looks == null)
                looks = visual.gameObject.AddComponent<HunterLook>();
            looks.Poser = poser;
            looks.Looks = HunterLooks.Select((entry, i) =>
            {
                var model = AddModel(entry.Model, visual, HunterModelOffset, i == 0 ? "Model" : $"Model ({entry.Model})");
                model.gameObject.SetActive(i == 0);
                return new HunterLook.Look { Name = entry.Name, Model = model, Trail = AddTrail(model) };
            }).ToArray();
            poser.Model = looks.Looks[0].Model;
            poser.Trail = looks.Looks[0].Trail;
        }

        private static GameObject BuildArrow()
        {
            var root = Node("Arrow", null, Vector3.zero, CombatRoomBuilder.HurtboxLayer);
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var circle = root.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            circle.radius = 0.22f;
            var health = root.AddComponent<Health>();
            Set(health, ("max", 1), ("team", Team.Enemy));
            root.AddComponent<Hurtbox>().Owner = health;
            var projectile = root.AddComponent<Projectile>();
            var visual = Node("Visual", root.transform, Vector3.zero);
            visual.AddComponent<AlignToVelocity>().Source = projectile;
            AddModel("Arrow", visual.transform, Vector3.zero);
            return root;
        }

        private static GameObject BuildHunter()
        {
            var root = Node("Hunter", null, Vector3.zero, CombatRoomBuilder.PlayerLayer);
            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.8f, 1.64f);
            capsule.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/_Project/Materials/Glide.physicsMaterial2D");
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            var motor = root.AddComponent<PlayerMotor>();
            motor.Visual = visual;
            var health = root.AddComponent<Health>();
            Set(health, ("max", 5), ("team", Team.Player), ("hitGrace", 0.6f));
            root.AddComponent<PlayerCombat>();
            root.AddComponent<CombatFeedback>().VisualRoot = visual;
            AddHunterLooks(visual, visual.gameObject.AddComponent<HunterPoser>());
            AddHurtbox<CapsuleCollider2D>("Hurtbox", root.transform, Vector2.zero, health).size = new Vector2(0.6f, 1.4f);
            return root;
        }

        private static GameObject BuildGoblinBlade()
        {
            var root = Node("GoblinBlade", null, Vector3.zero, CombatRoomBuilder.EnemyLayer);
            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.8f, 1.4f);
            capsule.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/_Project/Materials/Glide.physicsMaterial2D");
            var health = root.AddComponent<Health>();
            Set(health, ("max", 6), ("team", Team.Enemy));
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            var model = AddModel(BladeModel, visual, BladeModelOffset);
            var poser = visual.gameObject.AddComponent<GoblinBladePoser>();
            poser.Model = model;
            poser.Trail = AddTrail(model);
            var (bar, fill) = HealthBar(root.transform, 0.78f, 0.8f);
            AddHurtbox<BoxCollider2D>("Body hurtbox", root.transform, new Vector2(0.05f, -0.2f), health).size = new Vector2(0.75f, 1.0f);
            AddHurtbox<CircleCollider2D>("Head hurtbox", root.transform, new Vector2(0.15f, 0.36f), health).radius = 0.24f;
            root.AddComponent<Pursuer>().Visual = visual;
            var feedback = root.AddComponent<CombatFeedback>();
            feedback.VisualRoot = visual;
            feedback.HealthBar = bar;
            feedback.HealthFill = fill;
            feedback.TintTargets = Tinted(model, "Cleaver");
            return root;
        }

        private static GameObject BuildGoblinArcher(GameObject arrow)
        {
            var root = Node("GoblinArcher", null, Vector3.zero, CombatRoomBuilder.EnemyLayer);
            // Kinematic, so knockback moves it smoothly without gravity or collisions.
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var health = root.AddComponent<Health>();
            Set(health, ("max", 4), ("team", Team.Enemy));
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            var model = AddModel(ArcherModel, visual, Vector3.zero);
            visual.gameObject.AddComponent<GoblinArcherPoser>().Model = model;
            var muzzle = Node("Muzzle", visual, new Vector3(0.55f, 1.08f, 0f)).transform;
            var (bar, fill) = HealthBar(root.transform, 1.78f, 0.8f);
            AddHurtbox<BoxCollider2D>("Hurtbox", root.transform, new Vector2(0f, 0.7f), health).size = new Vector2(0.62f, 1.36f);
            var sentry = root.AddComponent<Sentry>();
            sentry.Visual = visual;
            sentry.Muzzle = muzzle;
            sentry.ProjectilePrefab = arrow.GetComponent<Projectile>();
            Set(sentry, ("aimAtTarget", true), ("maxAimAngle", 35f), ("projectileSpeed", ArrowSpeed), ("cooldown", ArcherCooldown),
                ("knockable", true), ("leash", ArcherLeash));
            var feedback = root.AddComponent<CombatFeedback>();
            feedback.VisualRoot = visual;
            feedback.HealthBar = bar;
            feedback.HealthFill = fill;
            feedback.TintTargets = Tinted(model, ArcherTinted);
            return root;
        }

        private static (GameObject bar, Transform fill) HealthBar(Transform parent, float height, float width)
        {
            var graphite = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Graphite.mat");
            var vital = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Vital.mat");
            var bar = Node("Health bar", parent, new Vector3(0f, height, -0.5f));
            Block("Back", bar.transform, Vector3.zero, new Vector3(width + 0.06f, 0.11f, 0.03f), graphite, false);
            var fill = Node("Fill", bar.transform, new Vector3(-width / 2f, 0f, -0.02f)).transform;
            Block("Level", fill, new Vector3(width / 2f, 0f, 0f), new Vector3(width, 0.06f, 0.03f), vital, false);
            return (bar, fill);
        }

        private static T AddHurtbox<T>(string name, Transform parent, Vector2 offset, Health owner) where T : Collider2D
        {
            var go = Node(name, parent, Vector3.zero, CombatRoomBuilder.HurtboxLayer);
            var collider = go.AddComponent<T>();
            collider.isTrigger = true;
            collider.offset = offset;
            go.AddComponent<Hurtbox>().Owner = owner;
            return collider;
        }

        private sealed class Props
        {
            public GameObject PineA, PineB, PineSmall, TrunkNear, RockA, RockB, RockC, StoneA, StoneB, StoneC;
            public GameObject Moss, Grass, Bush, Root, Pitcher, Rope, Lantern;
        }

        private static Props BuildProps()
        {
            var source = Model("ForestProps").transform;

            GameObject Prop(string name, bool shadows = true)
            {
                var part = source.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name) ??
                           throw new InvalidOperationException($"ForestProps.fbx has no {name}.");
                var go = new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = part.GetComponent<MeshRenderer>().sharedMaterials;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                return SavePrefab(go, PropDir);
            }

            return new Props
            {
                PineA = Prop("PineA"), PineB = Prop("PineB"), PineSmall = Prop("PineSmall"), TrunkNear = Prop("TrunkNear"),
                RockA = Prop("RockA"), RockB = Prop("RockB"), RockC = Prop("RockC"),
                StoneA = Prop("StoneBlockA"), StoneB = Prop("StoneBlockB"), StoneC = Prop("StoneBlockC"),
                Moss = Prop("MossSlab"), Grass = Prop("GrassTuft", false), Bush = Prop("Bush"), Root = Prop("Root"),
                Pitcher = Prop("Pitcher"), Rope = Prop("Rope"), Lantern = Prop("LanternPost")
            };
        }

        // ----------------------------------------------------------------------------------------------------------
        // Scene

        private static void BuildScene(GameObject hunterPrefab, GameObject bladePrefab, GameObject archerPrefab, Props p)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureLighting();

            var room = new GameObject("ForestEncounter");
            var course = Node("Course", room.transform, Vector3.zero).transform;
            var road = Node("Road", course, new Vector3(RoomWidth / 2f, 0f, 0f));
            var roadBox = road.AddComponent<BoxCollider2D>();
            roadBox.offset = new Vector2(0f, -3f);
            roadBox.size = new Vector2(RoomWidth + 24f, 6f);
            var ledge = Node("Ledge", course, new Vector3((LedgeLeft + RoomWidth + 0.5f) / 2f, 0.7f, 0f));
            ledge.AddComponent<BoxCollider2D>().size = new Vector2(RoomWidth + 0.5f - LedgeLeft, LedgeTop * 2f - 1.4f);
            Wall(course, -0.5f);
            Wall(course, RoomWidth + 0.5f);
            var spawn = Node("Spawn", course, new Vector3(SpawnX, 0.82f, 0f)).transform;
            var fall = Node("Fall zone", course, new Vector3(RoomWidth / 2f, -9f, 0f));
            var fallBox = fall.AddComponent<BoxCollider2D>();
            fallBox.isTrigger = true;
            fallBox.size = new Vector2(RoomWidth + 40f, 2f);
            var bounds = Node("Camera bounds", room.transform, new Vector3(RoomWidth / 2f, 5f, 0f));
            var boundsBox = bounds.AddComponent<BoxCollider2D>();
            boundsBox.isTrigger = true;
            boundsBox.size = new Vector2(RoomWidth, 50f);

            var hunter = (GameObject)PrefabUtility.InstantiatePrefab(hunterPrefab, room.transform);
            hunter.transform.position = spawn.position;
            var motor = hunter.GetComponent<PlayerMotor>();
            motor.Spawn = spawn;
            motor.FallZone = fallBox;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);

            BuildCamera(room.transform, hunter.transform, boundsBox);

            var encounters = Node("Encounters", room.transform, Vector3.zero).transform;
            var blade = (GameObject)PrefabUtility.InstantiatePrefab(bladePrefab, encounters);
            blade.transform.position = new Vector3(21f, 0.7f, 0f);
            var pursuer = blade.GetComponent<Pursuer>();
            Set(pursuer, ("leash", new Vector2(10.5f, LedgeLeft - 0.6f)));
            PrefabUtility.RecordPrefabInstancePropertyModifications(pursuer);
            var archer = (GameObject)PrefabUtility.InstantiatePrefab(archerPrefab, encounters);
            archer.transform.position = new Vector3(ArcherX, LedgeTop, 0f);
            var trigger = Node("Forest road", encounters, new Vector3(25f, 4f, 0f));
            var triggerBox = trigger.AddComponent<BoxCollider2D>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector2(30f, 8f);
            var encounter = trigger.AddComponent<Encounter>();
            encounter.Title = "Forest road";
            encounter.Hint = "The raised cleaver and the drawn bow come before each attack. Dodge through, then strike.";
            encounter.Enemies = new[] { blade.GetComponent<Health>(), archer.GetComponent<Health>() };

            var scenery = Node("Scenery", room.transform, Vector3.zero).transform;
            var (waiting, reached) = Lantern(scenery, p);
            BuildRoad(scenery, p);
            BuildLedge(scenery, p);
            BuildForest(scenery, p);
            BuildAtmosphere(scenery);

            var combatRoom = room.AddComponent<CombatRoom>();
            combatRoom.Player = hunter.GetComponent<PlayerCombat>();
            combatRoom.Encounters = new[] { encounter };
            combatRoom.ExitWaiting = waiting;
            combatRoom.ExitReached = reached;
            combatRoom.TrainingHint = "Follow the forest road east.";
            combatRoom.ClearedHint = "Road clear. The lantern is lit. Press R / View to fight again, or Tab / R3 for the next room.";
            room.AddComponent<CombatHud>();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
        }

        internal static void ConfigureLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.26f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.09f, 0.08f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 105f;

            var key = new GameObject("Moonlight").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.78f, 0.86f, 1f);
            key.intensity = 1.25f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.85f;
            key.transform.rotation = Quaternion.Euler(38f, 32f, 0f);
            var rim = new GameObject("Rim light").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.55f, 0.75f, 0.95f);
            rim.intensity = 0.55f;
            rim.shadows = LightShadows.None;
            rim.transform.rotation = Quaternion.Euler(18f, 205f, 0f);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = VolumeProfileAsset();
        }

        private static VolumeProfile VolumeProfileAsset()
        {
            string path = $"{Root}/ForestVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null)
                return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.1f);
            color.contrast.Override(10f);
            color.saturation.Override(-6f);
            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        internal static void BuildCamera(Transform room, Transform target, Collider2D bounds)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = FogColor;
            camera.orthographic = false;
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 400f;
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            cameraObject.AddComponent<CinemachineBrain>();

            // The Confiner2D needs the camera's forward along the plane normal, so the rig stays level and the
            // Recomposer tilts the view down after confinement. The view centre then sits 1.15 units above the
            // body, as in Phase 2.
            var offset = new Vector3(0f, 1.15f + CameraDistance * Mathf.Tan(CameraPitch * Mathf.Deg2Rad), -CameraDistance);
            var rig = Node("Side camera", room, target.position + offset);
            cameraObject.transform.SetPositionAndRotation(rig.transform.position, Quaternion.Euler(CameraPitch, 0f, 0f));
            var vcam = rig.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = target;
            var lens = LensSettings.Default;
            lens.FieldOfView = FieldOfView;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 400f;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            vcam.Lens = lens;
            var follow = rig.AddComponent<CinemachineFollow>();
            follow.FollowOffset = offset;
            var tracker = follow.TrackerSettings;
            tracker.BindingMode = BindingMode.WorldSpace;
            tracker.PositionDamping = new Vector3(0.24f, 0.58f, 0f);
            follow.TrackerSettings = tracker;
            rig.AddComponent<CinemachineConfiner2D>().BoundingShape2D = bounds;
            var tilt = rig.AddComponent<CinemachineRecomposer>();
            tilt.ApplyAfter = CinemachineCore.Stage.Finalize;
            tilt.Tilt = CameraPitch;
            tilt.ZoomScale = 1f;
        }

        private static void Wall(Transform course, float x)
        {
            var wall = Node("Wall", course, new Vector3(x, 5f, 0f));
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 20f);
        }

        private static (GameObject waiting, GameObject reached) Lantern(Transform parent, Props p)
        {
            var post = Place(p.Lantern, parent, new Vector3(38.2f, LedgeTop - 0.02f, 0.9f), 0f, 1f);
            post.name = "Exit lantern";
            var waiting = Node("Unlit", post.transform, Vector3.zero);
            Block("Glass", waiting.transform, new Vector3(0.42f, 1.78f, 0f), new Vector3(0.17f, 0.25f, 0.17f), Materials["LanternGlassDim"], false);
            var reached = Node("Lit", post.transform, Vector3.zero);
            Block("Glass", reached.transform, new Vector3(0.42f, 1.78f, 0f), new Vector3(0.17f, 0.25f, 0.17f), Materials["LanternGlassLit"], false);
            var light = Node("Light", reached.transform, new Vector3(0.42f, 1.7f, -0.3f)).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.68f, 0.35f);
            light.range = 6f;
            light.intensity = 4f;
            reached.SetActive(false);
            return (waiting, reached);
        }

        private static void BuildRoad(Transform scenery, Props p)
        {
            var road = Node("Road visuals", scenery, Vector3.zero).transform;
            float length = RoomWidth + 64f;
            float centre = RoomWidth / 2f;
            Block("Dirt", road, new Vector3(centre, -0.12f, 1.25f), new Vector3(length, 0.24f, 5.5f), Materials["Dirt"]);
            Block("Soil", road, new Vector3(centre, -3.24f, 1.25f), new Vector3(length, 6f, 5.5f), Materials["Soil"]);
            Block("Forest floor", road, new Vector3(centre, -0.55f, 45f), new Vector3(220f, 1f, 82f), Materials["ForestFloor"]);

            // Shaded stones and roots set into the cut face of the road, like the reference's soil band. They stay
            // dark so the band under the feet line never competes with the characters.
            for (float x = -12f; x < RoomWidth + 12f; x += R(2f, 4f))
            {
                var rock = Place(R(0f, 1f) < 0.5f ? p.RockA : p.RockC, road, new Vector3(x, R(-2.8f, -0.6f), R(-1.55f, -1.45f)),
                    R(0f, 360f), R(0.3f, 0.55f));
                rock.GetComponent<MeshRenderer>().sharedMaterial = Materials["RockShade"];
            }
            for (float x = -10f; x < RoomWidth + 10f; x += R(2.5f, 5f))
            {
                var root = Place(p.Root, road, new Vector3(x, -0.22f, -1.52f), 0f, R(0.8f, 1.3f));
                root.transform.rotation = Quaternion.Euler(0f, R(0f, 1f) < 0.5f ? 0f : 180f, R(-15f, 15f));
            }
            // Pebbles on the road surface, kept out of the gameplay band so they never look like obstacles.
            for (int i = 0; i < 70; i++)
            {
                float z = R(0f, 1f) < 0.7f ? R(0.7f, 3.8f) : R(-1.35f, -0.7f);
                Place(p.RockB, road, new Vector3(R(-10f, RoomWidth + 10f), -0.03f, z), R(0f, 360f), R(0.12f, 0.24f));
            }
            // Low grass on the front edge stays under the feet line in the camera view. Taller grass at the back edge.
            for (float x = -10f; x < RoomWidth + 10f; x += R(0.5f, 1.4f))
                Place(p.Grass, road, new Vector3(x, 0f, R(-1.48f, -1.36f)), R(0f, 360f), R(0.55f, 0.85f));
            for (float x = -10f; x < RoomWidth + 10f; x += R(0.35f, 0.9f))
                Place(p.Grass, road, new Vector3(x, -0.02f, R(3.8f, 4.4f)), R(0f, 360f), R(1.1f, 1.9f));
            for (float x = -8f; x < RoomWidth + 10f; x += R(3f, 6f))
                Place(R(0f, 1f) < 0.5f ? p.RockA : p.RockB, road, new Vector3(x, -0.05f, R(4.2f, 5.2f)), R(0f, 360f), R(0.7f, 1.3f));
        }

        private static void BuildLedge(Transform scenery, Props p)
        {
            var ledge = Node("Ledge visuals", scenery, Vector3.zero).transform;
            float right = RoomWidth + 8f;
            float width = right - LedgeLeft;
            Block("Core", ledge, new Vector3(LedgeLeft + width / 2f + 0.1f, LedgeTop / 2f - 0.05f, 1.4f),
                new Vector3(width, LedgeTop - 0.1f, 4.8f), Materials["LedgeCore"]);
            GameObject[] stones = { p.StoneA, p.StoneB, p.StoneC };
            float[] rows = { 0.28f, 0.78f, 1.25f, 1.64f };
            foreach (float y in rows)
            {
                for (float x = LedgeLeft + R(0.2f, 0.5f); x < right; x += R(0.75f, 1.15f))
                    Place(stones[rng.Next(stones.Length)], ledge, new Vector3(x, y, R(-1.12f, -1.0f)), R(-12f, 12f), R(0.85f, 1.15f));
                for (float z = -0.6f; z < 3.6f; z += R(0.8f, 1.1f))
                    Place(stones[rng.Next(stones.Length)], ledge, new Vector3(LedgeLeft + 0.12f, y, z), 90f + R(-10f, 10f), R(0.85f, 1.1f));
            }
            for (float x = LedgeLeft + 0.5f; x < right; x += 1.4f)
            {
                for (float z = -0.6f; z < 3.8f; z += 1.1f)
                    Place(p.Moss, ledge, new Vector3(x, LedgeTop - 0.07f, z), R(0f, 360f), R(0.9f, 1.1f));
            }
            // A bright lip along the front and left top edges keeps the landing edge readable.
            Block("Lip", ledge, new Vector3(LedgeLeft + width / 2f, LedgeTop - 0.02f, -1.2f), new Vector3(width + 0.2f, 0.1f, 0.24f), Materials["MossLip"]);
            Block("Lip", ledge, new Vector3(LedgeLeft - 0.05f, LedgeTop - 0.02f, 1.3f), new Vector3(0.24f, 0.1f, 5f), Materials["MossLip"]);
            for (float x = LedgeLeft + 0.3f; x < right; x += R(0.4f, 1.0f))
                Place(p.Grass, ledge, new Vector3(x, LedgeTop - 0.03f, R(-1.25f, -1.05f)), R(0f, 360f), R(0.4f, 0.65f));
            for (float x = LedgeLeft + 1f; x < right; x += R(1.5f, 3f))
                Place(p.Grass, ledge, new Vector3(x, LedgeTop, R(1.2f, 3.4f)), R(0f, 360f), R(1.2f, 1.8f));
            Place(p.Bush, ledge, new Vector3(35.5f, LedgeTop, 3.2f), 30f, 1.2f);
            Place(p.Bush, ledge, new Vector3(41.5f, LedgeTop, 2.6f), 120f, 1.4f);
            foreach (float x in new[] { 29.6f, 33.8f, 37.4f })
                Place(p.Root, ledge, new Vector3(x, LedgeTop + 0.02f, -1.18f), R(-20f, 20f), R(0.9f, 1.2f));
            // Loose rocks at the base, behind and in front of the gameplay plane, never on it.
            Place(p.RockC, ledge, new Vector3(25.6f, -0.05f, 1.6f), 40f, 0.9f);
            Place(p.RockA, ledge, new Vector3(25.9f, -0.05f, -1.05f), 160f, 0.55f);
        }

        private static void BuildForest(Transform scenery, Props p)
        {
            var near = Node("Near trunks", scenery, Vector3.zero).transform;
            // One trunk frames the start. With the camera confined, a near trunk further right would cross the
            // fighting span or hide the exit lantern.
            Place(p.TrunkNear, near, new Vector3(2.2f, 0f, -3.3f), 40f, 1.05f);
            foreach (float x in new[] { 2.5f, 13f, 24.5f, 35f })
                Place(p.Bush, near, new Vector3(x, -0.6f, -2.5f), R(0f, 360f), R(0.9f, 1.2f));

            var mid = Node("Mid trees", scenery, Vector3.zero).transform;
            (float x, float z, int kind, float scale)[] midTrees =
            {
                (-3f, 3.5f, 0, 1f), (1.5f, 6.5f, 1, 1.1f), (4.5f, 4.6f, 0, 0.95f), (7.5f, 8f, 1, 1f), (11f, 4.8f, 0, 1.05f),
                (14.5f, 7f, 1, 0.9f), (16.8f, 5f, 0, 1f), (23.2f, 5f, 1, 1.05f), (26f, 8.5f, 0, 1.1f), (29.5f, 5.6f, 1, 0.95f),
                (33f, 8f, 0, 1f), (36.5f, 5.2f, 1, 1.1f), (40f, 7.5f, 0, 1f), (43.5f, 4.8f, 1, 1f), (47f, 6.5f, 0, 1f)
            };
            foreach (var (x, z, kind, scale) in midTrees)
                Place(kind == 0 ? p.PineA : p.PineB, mid, new Vector3(x, -0.05f, z), R(0f, 360f), scale);
            Place(p.PineSmall, mid, new Vector3(19.5f, -0.05f, 10.5f), 40f, 1.3f);
            Place(p.PineSmall, mid, new Vector3(9f, -0.05f, 11f), 200f, 1.1f);

            // The suspended pitchers between two road-side pines, visible on a second look.
            var rope = Node("Pitcher line", mid, Vector3.zero).transform;
            Vector3 left = new(16.8f, 3.5f, 5f), sag = new(20f, 3.05f, 5f), right = new(23.2f, 3.5f, 5f);
            Span(p.Rope, rope, left, sag);
            Span(p.Rope, rope, sag, right);
            foreach (float x in new[] { 19.35f, 19.95f, 20.55f })
            {
                float t = Mathf.InverseLerp(left.x, sag.x, Mathf.Min(x, sag.x)) * (x <= sag.x ? 1f : 0f);
                float y = x <= sag.x ? Mathf.Lerp(left.y, sag.y, t) : Mathf.Lerp(sag.y, right.y, Mathf.InverseLerp(sag.x, right.x, x));
                Place(p.Pitcher, rope, new Vector3(x, y - 0.02f, 5f), R(0f, 360f), 1.15f);
            }

            var far = Node("Far trees", scenery, Vector3.zero).transform;
            GameObject[] pines = { p.PineA, p.PineB, p.PineSmall };
            for (int i = 0; i < 130; i++)
                Place(pines[rng.Next(3)], far, new Vector3(R(-30f, 72f), -0.05f, R(12f, 58f)), R(0f, 360f), R(0.8f, 1.4f));
            for (int i = 0; i < 70; i++)
                Place(pines[rng.Next(2)], far, new Vector3(R(-50f, 92f), -0.05f, R(58f, 85f)), R(0f, 360f), R(1.2f, 1.7f));
            for (int i = 0; i < 18; i++)
                Place(p.Bush, far, new Vector3(R(-12f, 52f), -0.05f, R(5f, 12f)), R(0f, 360f), R(0.8f, 1.5f));
        }

        private static void BuildAtmosphere(Transform scenery)
        {
            var air = Node("Atmosphere", scenery, Vector3.zero).transform;
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            void Sheet(string name, string material, float z, float width, float height, float y)
            {
                var go = Node(name, air, new Vector3(RoomWidth / 2f, y, z));
                go.transform.localScale = new Vector3(width, height, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Materials[material];
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            var band = GradientMesh("MistBand", new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f), 2.2f);
            void Band(float z, float width, float height)
            {
                var go = Node("Ground mist", air, new Vector3(RoomWidth / 2f, -0.1f, z));
                go.transform.localScale = new Vector3(width, height, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = band;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Materials["MistGround"];
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            Band(5.8f, 140f, 2.4f);
            Sheet("Mist near", "MistNear", 9.5f, 200f, 60f, 10f);
            Band(14f, 180f, 4f);
            Sheet("Mist mid", "MistMid", 21f, 240f, 80f, 15f);
            Band(28f, 220f, 6f);
            Sheet("Mist far", "MistFar", 40f, 300f, 100f, 20f);

            var sky = GradientMesh("SkyGradient", new Color(0.5f, 0.58f, 0.63f), new Color(0.17f, 0.22f, 0.3f), 1.4f);
            var skyObject = Node("Sky", air, new Vector3(RoomWidth / 2f, -15f, 95f));
            skyObject.transform.localScale = new Vector3(420f, 90f, 1f);
            skyObject.AddComponent<MeshFilter>().sharedMesh = sky;
            var skyRenderer = skyObject.AddComponent<MeshRenderer>();
            skyRenderer.sharedMaterial = Materials["Sky"];
            skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            skyRenderer.receiveShadows = false;
        }

        /// <summary>Vertical gradient quad from Y 0 to 1 with vertex colours. Saved in place to keep its GUID.</summary>
        private static Mesh GradientMesh(string name, Color bottom, Color top, float curve)
        {
            string path = $"{MeshDir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create)
                mesh = new Mesh { name = name };
            mesh.Clear();
            const int rows = 8;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= rows; i++)
            {
                float y = (float)i / rows;
                var c = Color.Lerp(bottom, top, Mathf.Pow(y, 1f / curve));
                vertices.Add(new Vector3(-0.5f, y, 0f));
                vertices.Add(new Vector3(0.5f, y, 0f));
                colors.Add(c);
                colors.Add(c);
                if (i == rows)
                    continue;
                int v = i * 2;
                triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (create)
                AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }
            return mesh;
        }

        private static void Span(GameObject rope, Transform parent, Vector3 from, Vector3 to)
        {
            var d = to - from;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(rope, parent);
            go.transform.position = from;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(d.magnitude, 1f, 1f);
        }

        /// <summary>
        /// Makes the forest the player's startup scene. Other entries keep their order, and the benchmark loads
        /// CombatRoom by name.
        /// </summary>
        private static void PlaceFirstInBuildList()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ----------------------------------------------------------------------------------------------------------
        // Helpers

        private static float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float yaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static GameObject Node(string name, Transform parent, Vector3 position, int layer = 0)
        {
            var go = new GameObject(name) { layer = layer };
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        private static MeshRenderer Block(string name, Transform parent, Vector3 position, Vector3 scale, Material material,
            bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (isStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return renderer;
        }

        private static void Set(Object target, params (string name, object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                var property = serialized.FindProperty(name) ??
                               throw new InvalidOperationException($"{target.GetType().Name} has no serialized field {name}.");
                switch (value)
                {
                    case Enum e: property.enumValueIndex = Convert.ToInt32(e); break;
                    case int i: property.intValue = i; break;
                    case float f: property.floatValue = f; break;
                    case bool b: property.boolValue = b; break;
                    case Vector2 v: property.vector2Value = v; break;
                    default: throw new ArgumentException($"Unsupported value for {name}.");
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
