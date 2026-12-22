using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// The AI-sculpted heroine look: a Hunyuan3D-2mv shape painted by Hunyuan3D-2 from the H01 turnaround, then fitted
    /// to the heroine rig and skinned by tools/blender/rig_ai_heroine.py. HeroineSculpt.fbx holds the skinned mesh,
    /// weighted to bones named after the joints of Heroine.fbx, including the swinging ponytail and mantle joints.
    /// HeroineSculpt_Normal.png carries the full-density shape's folds, baked onto the game mesh.
    /// The look is a second Heroine.fbx instance under the heroine's Visual. Its rigid body meshes are hidden, but the
    /// saber and scabbard stay. A SkinnedMeshRenderer under it uses that instance's joints as bones, so HunterPoser
    /// drives the sculpt like the original model. The sculpt look comes first, so it is the default, and the pause
    /// menu's Hunter option switches back to the original.
    /// Writes only Forest/Heroine/Sculpt/ import settings, HeroineSculpt.mat and the sculpt look in Heroine.prefab.
    /// </summary>
    public static class HeroineSculpt
    {
        public const string Folder = HeroineForest.RootFolder + "/Sculpt";
        public const string ModelPath = Folder + "/HeroineSculpt.fbx";
        public const string AlbedoPath = Folder + "/HeroineSculpt_Albedo.png";
        public const string NormalPath = Folder + "/HeroineSculpt_Normal.png";
        public const string MaterialPath = Folder + "/HeroineSculpt.mat";
        public const string LookName = "Heroine sculpt (AI)";
        public const string ModelName = "Heroine sculpt";
        public const string SkinName = "Sculpt skin";

        /// <summary>Rigid parts of Heroine.fbx that the sculpt does not model. Everything else is hidden.</summary>
        public static readonly string[] KeptParts = { "Saber", "Scabbard" };

        /// <summary>Margin around the rest mesh for the skin's bounds, wide enough for a lunge or a raised arm.</summary>
        private const float BoundsMargin = 0.8f;

        /// <summary>Strength of the baked folds. Below 1 keeps the painted look soft at gameplay distance.</summary>
        public const float NormalScale = 0.85f;

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) != null;

        [MenuItem("Tools/AIGC/Heroine/Install Sculpt Look")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureImports();
            BuildMaterial();
            // Edit the saved prefab in place, so the scene's instance and the prefab's other objects keep their IDs.
            var root = PrefabUtility.LoadPrefabContents(HeroineForest.PrefabPath);
            try
            {
                var visual = root.transform.Find("Visual")
                    ?? throw new InvalidOperationException($"{HeroineForest.PrefabPath} has no Visual child.");
                AddLook(visual);
                PrefabUtility.SaveAsPrefabAsset(root, HeroineForest.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Heroine] Installed the sculpt look in {HeroineForest.PrefabPath}.");
        }

        /// <summary>Sets the import settings of the sculpt model and texture, reimporting only what changed.</summary>
        public static void ConfigureImports()
        {
            var model = AssetImporter.GetAtPath(ModelPath) as ModelImporter
                ?? throw new InvalidOperationException($"Missing model: {ModelPath}");
            ForestModelImport.Configure(model);
            // Keep the skin and bones. The look uses only the mesh, so no avatar and no imported materials.
            model.animationType = ModelImporterAnimationType.Generic;
            model.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.skinWeights = ModelImporterSkinWeights.Standard;
            if (AssetDatabase.WriteImportSettingsIfDirty(ModelPath))
                AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);

            ConfigureTexture(AlbedoPath, isNormal: false);
            ConfigureTexture(NormalPath, isNormal: true);
        }

        private static void ConfigureTexture(string path, bool isNormal)
        {
            var texture = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new InvalidOperationException($"Missing texture: {path}");
            texture.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = !isNormal;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.maxTextureSize = 2048;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.mipmapEnabled = true;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>The sculpt's material: the heroine shader with the painted albedo and the baked normal map.</summary>
        public static Material BuildMaterial()
        {
            var shader = Shader.Find("AIGC/Heroine Surface") ?? AssetDatabase.LoadAssetAtPath<Shader>(HeroineForest.ShaderPath)
                ?? throw new InvalidOperationException("Shader AIGC/Heroine Surface is missing.");
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath)
                ?? throw new InvalidOperationException($"Missing texture: {AlbedoPath}");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath)
                ?? throw new InvalidOperationException($"Missing texture: {NormalPath}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "HeroineSculpt" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            // 0.96 leaves room for CombatFeedback's white hit flash, as on the other heroine materials.
            mat.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f, 1f));
            mat.SetFloat("_BumpScale", NormalScale);
            mat.SetFloat("_Smoothness", 0.14f);
            mat.SetFloat("_Metallic", 0f);
            // The paint already carries soft occlusion, so a little less painted wrap than the hand-made materials.
            mat.SetFloat("_Paint", 0.28f);
            mat.SetFloat("_RimStrength", 0.42f);
            mat.SetFloat("_Cull", 2f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>
        /// Adds the sculpt look to a heroine Visual as the first and default look, or updates the one already there in
        /// place, so a second run leaves the prefab unchanged. The Visual must already hold the original look, named
        /// <see cref="HeroineForest.LookName"/>.
        /// </summary>
        public static void AddLook(Transform visual)
        {
            var poser = visual.GetComponent<HunterPoser>()
                ?? throw new InvalidOperationException("The heroine Visual has no HunterPoser.");
            var look = visual.GetComponent<HunterLook>()
                ?? throw new InvalidOperationException("The heroine Visual has no HunterLook.");
            var original = look.Looks.FirstOrDefault(l => l.Name == HeroineForest.LookName);
            if (original.Model == null)
                throw new InvalidOperationException($"The heroine Visual has no '{HeroineForest.LookName}' look.");

            var rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroineForest.ModelPath)
                ?? throw new InvalidOperationException($"Missing model: {HeroineForest.ModelPath}");
            var sculptAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                ?? throw new InvalidOperationException($"Missing model: {ModelPath}");
            var source = sculptAsset.GetComponentInChildren<SkinnedMeshRenderer>(true)
                ?? throw new InvalidOperationException($"{ModelPath} has no skinned mesh.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) ?? BuildMaterial();
            var trailMaterial = AssetDatabase.LoadAssetAtPath<Material>(HeroineForest.TrailMaterialPath)
                ?? throw new InvalidOperationException($"Missing trail material: {HeroineForest.TrailMaterialPath}");

            var model = visual.Find(ModelName)?.gameObject;
            if (model != null && PrefabUtility.GetCorrespondingObjectFromSource(model) != rigAsset)
            {
                Object.DestroyImmediate(model);
                model = null;
            }
            if (model == null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(rigAsset, visual);
                model.name = ModelName;
            }
            model.SetActive(true);
            model.transform.SetLocalPositionAndRotation(original.Model.localPosition, original.Model.localRotation);
            model.transform.localScale = original.Model.localScale;
            // Hide the original's rigid body meshes. The blade trail, from an earlier run, manages itself.
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<BladeTrail>() == null))
                r.enabled = KeptParts.Any(part => Within(r.transform, part, model.transform));

            var joints = RigMath.Index(model.transform);
            var skinObject = Child(model.transform, SkinName, typeof(SkinnedMeshRenderer));
            // The skin sits where the mesh sat in HeroineSculpt.fbx, so the bind poses fit without changing vertices.
            var placement = sculptAsset.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            skinObject.transform.SetLocalPositionAndRotation(placement.GetPosition(), placement.rotation);
            skinObject.transform.localScale = placement.lossyScale;

            var skin = skinObject.GetComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = source.sharedMesh;
            skin.bones = source.bones.Select(b => joints.TryGetValue(b.name, out var joint)
                ? joint
                : throw new InvalidOperationException($"{ModelPath} bone {b.name} is not a joint of Heroine.fbx.")).ToArray();
            skin.rootBone = joints["Hips"];
            skin.sharedMaterial = material;
            skin.shadowCastingMode = ShadowCastingMode.On;
            skin.updateWhenOffscreen = false;
            skin.localBounds = RootBounds(skin);

            var trailObject = Child(model.transform, "Blade trail", typeof(MeshFilter), typeof(MeshRenderer), typeof(BladeTrail));
            var trailRenderer = trailObject.GetComponent<MeshRenderer>();
            trailRenderer.sharedMaterial = trailMaterial;
            trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            trailRenderer.receiveShadows = false;
            var trail = trailObject.GetComponent<BladeTrail>();

            var sculpt = new HunterLook.Look { Name = LookName, Model = model.transform, Trail = trail };
            look.Looks = look.Looks.Where(l => l.Name != LookName && l.Model != null).Prepend(sculpt).ToArray();
            foreach (var other in look.Looks.Skip(1))
                other.Model.gameObject.SetActive(false);
            poser.Model = model.transform;
            poser.Trail = trail;
        }

        /// <summary>The named child with the given components, created when missing.</summary>
        private static GameObject Child(Transform parent, string name, params Type[] components)
        {
            var existing = parent.Find(name);
            if (existing != null && components.All(c => existing.GetComponent(c) != null))
                return existing.gameObject;
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);
            var child = new GameObject(name, components);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static bool Within(Transform t, string part, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                if (t.name == part)
                    return true;
            }
            return false;
        }

        /// <summary>The rest mesh's bounds in the root bone's space, with room for the poses.</summary>
        private static Bounds RootBounds(SkinnedMeshRenderer skin)
        {
            var b = skin.sharedMesh.bounds;
            var toRoot = skin.rootBone.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var bounds = new Bounds(toRoot.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(toRoot.MultiplyPoint3x4(corner));
            }
            bounds.Expand(BoundsMargin);
            return bounds;
        }
    }

    /// <summary>
    /// Gives the bones of HeroineSculpt.fbx the rest frames of the Heroine.fbx joints, which have no rotation, and
    /// recomputes the bind poses to match. The joints keep their positions, so the rest mesh does not move.
    /// A SkinnedMeshRenderer that uses the Heroine.fbx joints as bones then shows the rest mesh unchanged.
    /// </summary>
    internal sealed class HeroineSculptImport : AssetPostprocessor
    {
        // Raise to reimport the sculpt after changing this postprocessor.
        public override uint GetVersion() => 1;

        private void OnPostprocessModel(GameObject root)
        {
            if (!string.Equals(assetPath, HeroineSculpt.ModelPath, StringComparison.OrdinalIgnoreCase))
                return;
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = skin.bones;
                // Parents come before children, and every bone keeps its position as its parent turns.
                var ordered = root.GetComponentsInChildren<Transform>(true).Where(bones.Contains).ToArray();
                var positions = ordered.Select(t => t.position).ToArray();
                for (int i = 0; i < ordered.Length; i++)
                    ordered[i].SetPositionAndRotation(positions[i], root.transform.rotation);
                var mesh = skin.sharedMesh;
                mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * skin.transform.localToWorldMatrix).ToArray();
            }
        }
    }
}
