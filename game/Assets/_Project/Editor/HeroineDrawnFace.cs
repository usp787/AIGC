using System;
using UnityEditor;
using UnityEngine;

namespace AIGC.Editor
{
    /// <summary>
    /// The illustrated heroine with a drawn face. The painted face of the sculpt gives way to flat skin, and her forelocks,
    /// brows, eyes and mouth are one small picture that the shader lays over it, so an expression only needs another picture.
    /// Her nose is smaller. See docs/character-face-study.md, version E. It is the default look.
    /// HeroineDrawnFace.fbx and its two maps come from tools/blender/face_heroine.py, HeroineFaceCard.png from
    /// tools/pipeline/draw_face_card.py. The mantle, the ponytail, the saber and all shaders are those of HeroineIllustrated,
    /// which must be installed first.
    /// Writes only Forest/Heroine/DrawnFace/ and the drawn-face look in Heroine.prefab.
    /// </summary>
    public static class HeroineDrawnFace
    {
        public const string Folder = HeroineForest.RootFolder + "/DrawnFace";
        public const string ModelPath = Folder + "/HeroineDrawnFace.fbx";
        public const string LitPath = Folder + "/HeroineDrawnFace_Lit.png";
        /// <summary>Its alpha says where the card may show.</summary>
        public const string ShadePath = Folder + "/HeroineDrawnFace_Shade.png";
        public const string CardPath = Folder + "/HeroineFaceCard.png";
        public const string BodyPath = Folder + "/HeroineDrawnFace.mat";
        public const string InkPath = Folder + "/HeroineDrawnFaceInk.mat";
        public const string LookName = "Drawn face (AI)";
        public const string ModelName = "Heroine drawn face";
        public const string BodyMesh = "HeroineDrawnFaceBody";
        public const string Keyword = "_FACE_CARD";

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) != null
            && AssetDatabase.LoadAssetAtPath<Texture2D>(CardPath) != null;

        [MenuItem("Tools/AIGC/Heroine/Install Drawn Face Look")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureImports();
            BuildMaterials();
            // Edit the saved prefab in place, so the scenes' instances and the prefab's other objects keep their IDs.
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
            Debug.Log($"[Heroine] Installed the drawn-face look in {HeroineForest.PrefabPath}.");
        }

        public static void ConfigureImports()
        {
            HeroineSculpt.ConfigureSkinnedModel(ModelPath);
            HeroineSculpt.ConfigureTexture(LitPath, isNormal: false);
            HeroineSculpt.ConfigureTexture(ShadePath, isNormal: false);
            HeroineSculpt.ConfigureTexture(CardPath, isNormal: false);
            // Spreads the colours of the drawing into its empty parts, so small mip levels get no dark fringe.
            ((TextureImporter)AssetImporter.GetAtPath(CardPath)).alphaIsTransparency = true;
            if (AssetDatabase.WriteImportSettingsIfDirty(CardPath))
                AssetDatabase.ImportAsset(CardPath, ImportAssetOptions.ForceUpdate);
        }

        public static void BuildMaterials()
        {
            var body = HeroineIllustrated.Paint(BodyPath, LitPath, ShadePath);
            body.SetTexture("_FaceMap", HeroineIllustrated.Load<Texture2D>(CardPath));
            body.SetFloat("_FaceCard", 1f);
            body.EnableKeyword(Keyword);
            HeroineIllustrated.Save(body);
            var ink = HeroineIllustrated.Ink(InkPath, ShadePath);
            ink.SetFloat("_FaceSoftness", 0.75f);
            HeroineIllustrated.Save(ink);
        }

        /// <summary>Adds the look, or updates the one already there in place. The Visual must already hold the original look.</summary>
        public static void AddLook(Transform visual) =>
            HeroineIllustrated.AddLook(visual, LookName, ModelName, ModelPath, BodyMesh, BodyPath, InkPath);

        /// <summary>
        /// Turns the normals of her face toward those of a ball inside the head, so the shadow falls along one calm edge and
        /// not around every bump of the sculpt. The point and the normal are in the space of the model: forward, up, side.
        /// </summary>
        internal static Vector3 RoundFace(Vector3 point, Vector3 normal)
        {
            const float strength = 0.85f;
            var ball = new Vector3(point.x - 0.06f, (point.y - 1.57f) * 0.6f, point.z).normalized;
            float share = strength * Mathf.Clamp01((point.y - 1.50f) / 0.03f) * Mathf.Clamp01((1.64f - point.y) / 0.03f)
                * Mathf.Clamp01((point.x - 0.07f) / 0.05f);
            return Vector3.Lerp(normal, ball, share).normalized;
        }
    }
}
