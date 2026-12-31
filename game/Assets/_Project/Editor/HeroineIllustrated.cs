using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AIGC.Editor
{
    /// <summary>
    /// The illustrated heroine look: the sculpt drawn after plate C instead of lit like a real material. Each area of her
    /// costume has a lit and a shadow colour, a key light that belongs to her chooses between them on smoothed normals,
    /// and a cool rim and an ink line separate her from the forest. See docs/character-quality-study.md, route 1.
    /// HeroineIllustrated.fbx comes from tools/blender/dress_heroine.py. It holds the sculpt without its fused ponytail,
    /// and a separate mantle and ponytail on two chains of joints that HunterPoser swings through SwingChain. The body's
    /// colour maps come from tools/blender/paint_heroine_regions.py.
    /// HeroineDrawnFace puts another body on the same model.
    /// Writes only Forest/Heroine/Illustrated/ and the illustrated look in Heroine.prefab.
    /// </summary>
    public static class HeroineIllustrated
    {
        public const string Folder = HeroineForest.RootFolder + "/Illustrated";
        public const string LitPath = Folder + "/HeroineIllustrated_Lit.png";
        public const string ShadePath = Folder + "/HeroineIllustrated_Shade.png";
        public const string ModelPath = Folder + "/HeroineIllustrated.fbx";
        public const string TrailingLitPath = Folder + "/HeroineTrailing_Lit.png";
        public const string TrailingShadePath = Folder + "/HeroineTrailing_Shade.png";
        public const string BodyPath = Folder + "/HeroineIllustrated.mat";
        public const string InkPath = Folder + "/HeroineInk.mat";
        public const string TrailingPath = Folder + "/HeroineTrailing.mat";
        public const string TrailingInkPath = Folder + "/HeroineTrailingInk.mat";
        public const string BodyShaderPath = Folder + "/HeroineIllustrated.shader";
        public const string InkShaderPath = Folder + "/HeroineInk.shader";
        public const string LookName = "Illustrated (AI)";
        public const string ModelName = "Heroine illustrated";
        public const string BodyMesh = "HeroineIllustratedBody";
        public const string TrailingMesh = "HeroineTrailing";
        public const string TrailingSkinName = "Trailing skin";

        /// <summary>First joint of each swinging chain in the model file, and the joint of Heroine.fbx it hangs from.</summary>
        private static readonly (string chain, string parent)[] Chains = { ("Mantle", "Spine"), ("Hair", "Head") };

        /// <summary>Materials of the original saber and scabbard that get an illustrated version, by name.</summary>
        private static readonly string[] PropMaterials = { "HeroineMetal", "HeroineClothLeather" };

        /// <summary>
        /// Multiplied with her colours while a dodge makes her invulnerable. The tint of the hunter turns red cloth and skin
        /// green, so hers is much paler: a cool flash over the same colours.
        /// </summary>
        private static readonly Color DodgeTint = new(0.76f, 0.93f, 1f);

        /// <summary>The mesh UV channel that holds the smoothed normals, TEXCOORD3 in the shaders.</summary>
        public const int SmoothNormalChannel = 3;

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) != null
            && AssetDatabase.LoadAssetAtPath<Texture2D>(LitPath) != null;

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
                var combat = new SerializedObject(root.GetComponent<PlayerCombat>());
                combat.FindProperty("dodgeTint").colorValue = DodgeTint;
                combat.ApplyModifiedPropertiesWithoutUndo();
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
            HeroineSculpt.ConfigureSkinnedModel(ModelPath);
            foreach (string path in new[] { LitPath, ShadePath, TrailingLitPath, TrailingShadePath })
                HeroineSculpt.ConfigureTexture(path, isNormal: false);
        }

        /// <summary>Creates or updates the body, mantle, ink and saber materials.</summary>
        public static void BuildMaterials()
        {
            Paint(BodyPath, LitPath, ShadePath);
            Ink(InkPath, ShadePath);
            // The hanging hair and the back of the mantle face the rim light with their whole side, not only an edge. At
            // full strength it washes their colour out.
            var trailing = Paint(TrailingPath, TrailingLitPath, TrailingShadePath);
            trailing.SetColor("_RimColor", new Color(0.06f, 0.09f, 0.125f));
            trailing.SetFloat("_RimStart", 0.6f);
            Save(trailing);
            Ink(TrailingInkPath, TrailingShadePath);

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

        /// <summary>Creates or updates a material that draws a lit and a shadow map.</summary>
        internal static Material Paint(string path, string litPath, string shadePath)
        {
            var material = Prepare(path, BodyShaderPath);
            material.SetTexture("_BaseMap", Load<Texture2D>(litPath));
            material.SetTexture("_ShadeMap", Load<Texture2D>(shadePath));
            material.SetColor("_ShadeTint", Color.white);
            Save(material);
            return material;
        }

        /// <summary>
        /// Creates or updates an ink material. The line takes the shadow colour under it, darker and cooler. Pure black
        /// would sink into the forest.
        /// </summary>
        internal static Material Ink(string path, string shadePath)
        {
            var material = Prepare(path, InkShaderPath);
            material.SetTexture("_BaseMap", Load<Texture2D>(shadePath));
            Save(material);
            return material;
        }

        private static string PropPath(string original) => $"{Folder}/{original}Illustrated.mat";

        /// <summary>
        /// Adds the illustrated look, or updates the one already there in place. The Visual must already hold the
        /// original look.
        /// </summary>
        public static void AddLook(Transform visual) =>
            AddLook(visual, LookName, ModelName, ModelPath, BodyMesh, BodyPath, InkPath);

        /// <summary>
        /// Adds or updates an illustrated look with the given body. The mantle, the ponytail, the saber and the scabbard are
        /// the same in all of them.
        /// </summary>
        internal static void AddLook(Transform visual, string lookName, string modelName, string bodyModel, string bodyMesh,
            string bodyMaterial, string inkMaterial)
        {
            var illustrated = HeroineSculpt.BuildModel(visual, lookName, modelName);
            AddChains(illustrated.Model);
            HeroineSculpt.AddSkin(illustrated.Model, HeroineSculpt.SkinName, bodyModel, bodyMesh, "Hips",
                Load<Material>(bodyMaterial), Load<Material>(inkMaterial));
            HeroineSculpt.AddSkin(illustrated.Model, TrailingSkinName, ModelPath, TrailingMesh, "Spine",
                Load<Material>(TrailingPath), Load<Material>(TrailingInkPath));
            var original = Load<GameObject>(HeroineForest.ModelPath).GetComponentsInChildren<MeshRenderer>(true)
                .ToDictionary(r => r.name, r => r.sharedMaterials);
            foreach (var r in illustrated.Model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.enabled && HeroineSculpt.KeptParts.Any(part => HeroineSculpt.Within(r.transform, part, illustrated.Model)))
                    r.sharedMaterials = original[r.name].Select(m => Load<Material>(PropPath(m.name))).ToArray();
            }
            HeroineForest.RegisterLook(visual, illustrated);
        }

        /// <summary>Adds the joints of the mantle and the ponytail, which Heroine.fbx does not have, at their rest places.</summary>
        private static void AddChains(Transform model)
        {
            var asset = Load<GameObject>(ModelPath).transform;
            var bones = RigMath.Index(asset);
            var joints = RigMath.Index(model);
            foreach (var (chain, parent) in Chains)
            {
                var above = joints[parent];
                int link = 1;
                for (; bones.TryGetValue($"{chain}.{link}", out var bone); link++)
                {
                    var joint = HeroineSculpt.Child(above, bone.name).transform;
                    joint.SetPositionAndRotation(model.TransformPoint(asset.InverseTransformPoint(bone.position)), model.rotation);
                    above = joint;
                }
                if (link == 1)
                    throw new InvalidOperationException($"{ModelPath} has no {chain}.1.");
            }
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing asset: {path}");

        internal static Material Prepare(string path, string shaderPath)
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

        internal static void Save(Material material)
        {
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
    }
}
