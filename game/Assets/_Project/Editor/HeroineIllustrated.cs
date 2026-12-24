using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AIGC.Editor
{
    /// <summary>
    /// The illustrated heroine look: the mesh of <see cref="HeroineSculpt"/> drawn after plate C instead of lit like a
    /// real material. Each area of her costume has a lit and a shadow colour, a key light that belongs to her chooses
    /// between them on smoothed normals, and a cool rim and an ink line separate her from the forest. See
    /// docs/character-quality-study.md, route 1.
    /// The two colour maps come from tools/blender/paint_heroine_regions.py. The look is one more model under the
    /// heroine's Visual and the last choice of the pause menu's Hunter option. The default look does not change.
    /// Writes only Forest/Heroine/Illustrated/ and the illustrated look in Heroine.prefab.
    /// </summary>
    public static class HeroineIllustrated
    {
        public const string Folder = HeroineForest.RootFolder + "/Illustrated";
        public const string LitPath = Folder + "/HeroineIllustrated_Lit.png";
        public const string ShadePath = Folder + "/HeroineIllustrated_Shade.png";
        public const string BodyPath = Folder + "/HeroineIllustrated.mat";
        public const string InkPath = Folder + "/HeroineInk.mat";
        public const string BodyShaderPath = Folder + "/HeroineIllustrated.shader";
        public const string InkShaderPath = Folder + "/HeroineInk.shader";
        public const string LookName = "Illustrated (AI)";
        public const string ModelName = "Heroine illustrated";

        /// <summary>Materials of the original saber and scabbard that get an illustrated version, by name.</summary>
        private static readonly string[] PropMaterials = { "HeroineMetal", "HeroineClothLeather" };

        /// <summary>The mesh UV channel that holds the smoothed normals, TEXCOORD3 in the shaders.</summary>
        public const int SmoothNormalChannel = 3;

        public static bool Available => HeroineSculpt.Available && AssetDatabase.LoadAssetAtPath<Texture2D>(LitPath) != null
            && AssetDatabase.LoadAssetAtPath<Texture2D>(ShadePath) != null;

        [MenuItem("Tools/AIGC/Heroine/Install Illustrated Look")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureImports();
            BuildMaterials();
            // Edit the saved prefab in place, so the scene's instance and the prefab's other objects keep their IDs.
            var root = PrefabUtility.LoadPrefabContents(HeroineForest.PrefabPath);
            try
            {
                AddLook(root.transform.Find("Visual")
                    ?? throw new InvalidOperationException($"{HeroineForest.PrefabPath} has no Visual child."));
                PrefabUtility.SaveAsPrefabAsset(root, HeroineForest.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Heroine] Installed the illustrated look in {HeroineForest.PrefabPath}.");
        }

        public static void ConfigureImports()
        {
            foreach (string path in new[] { LitPath, ShadePath })
                HeroineSculpt.ConfigureTexture(path, isNormal: false);
        }

        /// <summary>Creates or updates the body, ink and saber materials.</summary>
        public static void BuildMaterials()
        {
            var lit = Load<Texture2D>(LitPath);
            var shade = Load<Texture2D>(ShadePath);

            var body = Prepare(BodyPath, BodyShaderPath);
            body.SetTexture("_BaseMap", lit);
            body.SetTexture("_ShadeMap", shade);
            body.SetColor("_ShadeTint", Color.white);
            Save(body);

            // The line takes the shadow colour under it, darker and cooler. Pure black would sink into the forest.
            var ink = Prepare(InkPath, InkShaderPath);
            ink.SetTexture("_BaseMap", shade);
            Save(ink);

            // The saber and scabbard keep their own textures. Their shadow is the same colour through a cool tint.
            foreach (string name in PropMaterials)
            {
                var texture = Load<Material>($"{HeroineForest.MaterialsFolder}/{name}.mat").GetTexture("_BaseMap");
                var prop = Prepare(PropPath(name), BodyShaderPath);
                prop.SetTexture("_BaseMap", texture);
                prop.SetTexture("_ShadeMap", texture);
                prop.SetColor("_ShadeTint", new Color(0.42f, 0.47f, 0.58f));
                Save(prop);
            }
        }

        private static string PropPath(string original) => $"{Folder}/{original}Illustrated.mat";

        /// <summary>
        /// Adds the illustrated look after the others, or updates the one already there in place. The Visual must
        /// already hold the original look. The active look and the default stay as they are.
        /// </summary>
        public static void AddLook(Transform visual)
        {
            var look = visual.GetComponent<HunterLook>()
                ?? throw new InvalidOperationException("The heroine Visual has no HunterLook.");
            var illustrated = HeroineSculpt.BuildModel(visual, look, LookName, ModelName, Load<Material>(BodyPath), Load<Material>(InkPath));
            var original = Load<GameObject>(HeroineForest.ModelPath).GetComponentsInChildren<MeshRenderer>(true)
                .ToDictionary(r => r.name, r => r.sharedMaterials);
            foreach (var r in illustrated.Model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.enabled && HeroineSculpt.KeptParts.Any(part => HeroineSculpt.Within(r.transform, part, illustrated.Model)))
                    r.sharedMaterials = original[r.name].Select(m => Load<Material>(PropPath(m.name))).ToArray();
            }
            illustrated.Model.gameObject.SetActive(false);
            look.Looks = look.Looks.Where(l => l.Name != LookName && l.Model != null).Append(illustrated).ToArray();
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing asset: {path}");

        private static Material Prepare(string path, string shaderPath)
        {
            var shader = Load<Shader>(shaderPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            // Not 1: CombatFeedback's white hit flash must stand out from the material's own tint.
            material.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f, 1f));
            return material;
        }

        private static void Save(Material material)
        {
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
    }
}
