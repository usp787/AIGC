using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Both goblins drawn like the illustrated heroine. tools/blender/illustrate_goblins.py fuses the bodies of the
    /// Neon and Opus models into one skinned mesh each, with a lit and a shadow colour map. The installer puts that skin
    /// on the joints of the saved goblin prefabs, so the posers, hitboxes and timings stay theirs. The weapons keep their
    /// shapes and moving parts, and take flat colours from a strip at the bottom of the same maps.
    /// Writes only Forest/Goblins/ and the two goblins in ForestHeroine.unity. The new prefabs are variants, and the
    /// other rooms keep the original goblins.
    /// </summary>
    public static class GoblinIllustrated
    {
        public const string Folder = "Assets/_Project/Forest/Goblins";
        public const string SourceFolder = "Assets/_Project/Forest/Prefabs";
        public const string SkinName = "Illustrated skin";
        /// <summary>UV channel of the weapons' outline directions, TEXCOORD4 in the ink shader.</summary>
        public const int HullChannel = 4;

        public static readonly string[] Goblins = { "GoblinBlade", "GoblinArcher" };
        /// <summary>Weapon parts by joint name. They stay separate, because the posers move them on their own.</summary>
        public static readonly string[] Weapons = { "Cleaver", "Bow", "BowLimb.Upper", "BowLimb.Lower", "NockedArrow" };
        /// <summary>Thinner than their own ink line would be.</summary>
        public static readonly string[] Strings = { "String.Upper", "String.Lower" };

        public static string SkinPath(string goblin) => $"{Folder}/{goblin}Illustrated.fbx";
        public static string LitPath(string goblin) => $"{Folder}/{goblin}_Lit.png";
        public static string ShadePath(string goblin) => $"{Folder}/{goblin}_Shade.png";
        public static string PrefabPath(string name) => $"{Folder}/{name}Illustrated.prefab";
        public static string BodyPath(string goblin) => $"{Folder}/{goblin}Illustrated.mat";
        public static string WeaponPath(string goblin) => $"{Folder}/{goblin}Weapon.mat";
        public static string InkPath(string goblin) => $"{Folder}/{goblin}Ink.mat";

        [Serializable]
        private sealed class Swatches
        {
            public string[] names;
            public float v;
        }

        [MenuItem("Tools/AIGC/Heroine/Install Illustrated Goblins")]
        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var swatches = JsonUtility.FromJson<Swatches>(File.ReadAllText($"{Folder}/swatches.json"));
            foreach (string goblin in Goblins)
            {
                HeroineSculpt.ConfigureSkinnedModel(SkinPath(goblin));
                HeroineSculpt.ConfigureTexture(LitPath(goblin), isNormal: false);
                HeroineSculpt.ConfigureTexture(ShadePath(goblin), isNormal: false);
                HeroineIllustrated.Paint(BodyPath(goblin), LitPath(goblin), ShadePath(goblin));
                HeroineIllustrated.Ink(InkPath(goblin), ShadePath(goblin));
                var weapon = HeroineIllustrated.Paint(WeaponPath(goblin), LitPath(goblin), ShadePath(goblin));
                // The orange warning before an attack shows on the weapon.
                weapon.SetFloat("_TintReplaces", 1f);
                HeroineIllustrated.Save(weapon);
            }

            var arrow = BuildVariant("Arrow", root => Rearm(root.transform, "GoblinArcher", "Arrow", swatches, _ => true));
            foreach (string goblin in Goblins)
            {
                BuildVariant(goblin, root =>
                {
                    Dress(root, goblin, swatches);
                    if (root.TryGetComponent<Sentry>(out var sentry))
                        sentry.ProjectilePrefab = arrow.GetComponent<Projectile>();
                });
            }
            InstallScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[Goblins] Installed the illustrated goblins in ForestHeroine.unity.");
        }

        /// <summary>
        /// Creates a variant of a saved forest prefab, or edits the variant already there in place, so that its objects
        /// keep their IDs.
        /// </summary>
        private static GameObject BuildVariant(string name, Action<GameObject> edit)
        {
            string path = PrefabPath(name);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(HeroineIllustrated.Load<GameObject>($"{SourceFolder}/{name}.prefab"));
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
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
            return HeroineIllustrated.Load<GameObject>(path);
        }

        private static void Dress(GameObject root, string goblin, Swatches swatches)
        {
            var model = root.GetComponentInChildren<BlockoutPoser>(true).Model;
            HeroineSculpt.AddSkin(model, SkinName, SkinPath(goblin), null, "Hips",
                HeroineIllustrated.Load<Material>(BodyPath(goblin)), HeroineIllustrated.Load<Material>(InkPath(goblin)));
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<BladeTrail>() == null)
                    r.enabled = Weapons.Contains(r.name) || Strings.Contains(r.name);
            }
            Rearm(model, goblin, goblin, swatches, r => r.enabled && r.GetComponent<BladeTrail>() == null);
            // The original colour turns the drawn body black. This one leaves a grey figure with its shapes.
            var feedback = new SerializedObject(root.GetComponent<CombatFeedback>());
            feedback.FindProperty("defeatColor").colorValue = new Color(0.44f, 0.47f, 0.55f);
            feedback.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Gives weapon parts a one-material copy of their mesh, coloured from the swatches of a goblin's maps.</summary>
        private static void Rearm(Transform root, string goblin, string owner, Swatches swatches, Func<MeshRenderer, bool> chosen)
        {
            var paint = HeroineIllustrated.Load<Material>(WeaponPath(goblin));
            var ink = HeroineIllustrated.Load<Material>(InkPath(goblin));
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true).Where(chosen))
            {
                // The prefab the variant is based on holds the original mesh and materials, also on a second run.
                var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r);
                var mesh = BuildWeapon(original.GetComponent<MeshFilter>().sharedMesh, original.sharedMaterials, swatches);
                r.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, $"{owner}_{r.name.Replace('.', '_')}");
                r.sharedMaterials = Strings.Contains(r.name) ? new[] { paint } : new[] { paint, ink };
            }
        }

        /// <summary>
        /// Copies a mesh into one submesh, because a second material draws only the last submesh. Every vertex points at
        /// the swatch of its old material, and carries the average direction of the faces that meet at its place.
        /// </summary>
        private static Mesh BuildWeapon(Mesh source, Material[] materials, Swatches swatches)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            var points = new List<Vector3>();
            var directions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var corners = new Dictionary<Vector3, Vector3>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                // The flying arrow's binding uses an older leather than the nocked one.
                int swatch = Array.IndexOf(swatches.names, materials[s].name == "GoblinLeather" ? "GoblinStrap" : materials[s].name);
                if (swatch < 0)
                    throw new InvalidOperationException($"{source.name}: no swatch for {materials[s].name}.");
                var uv = new Vector2((swatch + 0.5f) / swatches.names.Length, swatches.v);
                var moved = new Dictionary<int, int>();
                var faces = source.GetTriangles(s);
                for (int i = 0; i < faces.Length; i++)
                {
                    int v = faces[i];
                    if (!moved.TryGetValue(v, out int k))
                    {
                        moved[v] = k = points.Count;
                        points.Add(vertices[v]);
                        directions.Add(normals[v]);
                        uvs.Add(uv);
                    }
                    triangles.Add(k);
                }
                for (int i = 0; i < faces.Length; i += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 at = vertices[faces[i + k]], a = vertices[faces[i + (k + 1) % 3]] - at, b = vertices[faces[i + (k + 2) % 3]] - at;
                        // By angle, so that the split of a flat side into triangles does not tilt the result.
                        corners.TryGetValue(at, out var sum);
                        corners[at] = sum + Unit(Vector3.Cross(a, b)) * Vector3.Angle(a, b);
                    }
                }
            }
            var mesh = new Mesh { name = source.name };
            mesh.SetVertices(points);
            mesh.SetNormals(directions);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(HullChannel, points.Select((p, i) => corners[p].sqrMagnitude > 1e-6f ? Unit(corners[p]) : directions[i]).ToList());
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Vector3.normalized returns zero for the short cross products of small faces.</summary>
        private static Vector3 Unit(Vector3 v)
        {
            float length = v.magnitude;
            return length > 0f ? v / length : Vector3.zero;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{Folder}/Meshes"))
                AssetDatabase.CreateFolder(Folder, "Meshes");
            string path = $"{Folder}/Meshes/{name}.asset";
            mesh.name = name;
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, saved);
            Object.DestroyImmediate(mesh);
            AssetDatabase.SaveAssetIfDirty(saved);
            return saved;
        }

        /// <summary>
        /// Swaps the goblins of ForestHeroine.unity for their variants. Positions and the references of the encounter
        /// and the ground stay. A second run finds the variants and leaves the scene alone.
        /// </summary>
        private static void InstallScene()
        {
            var scene = EditorSceneManager.OpenScene(HeroineForest.ScenePath, OpenSceneMode.Single);
            var settings = new PrefabReplacingSettings
            {
                objectMatchMode = ObjectMatchMode.ByHierarchy,
                prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides,
                changeRootNameToAssetName = false
            };
            bool changed = false;
            foreach (string goblin in Goblins)
            {
                var original = HeroineIllustrated.Load<GameObject>($"{SourceFolder}/{goblin}.prefab");
                var variant = HeroineIllustrated.Load<GameObject>(PrefabPath(goblin));
                foreach (var health in Object.FindObjectsByType<Health>(FindObjectsInactive.Include))
                {
                    var instance = health.gameObject;
                    if (PrefabUtility.GetCorrespondingObjectFromSource(instance) != original)
                        continue;
                    PrefabUtility.ReplacePrefabAssetOfPrefabInstance(instance, variant, settings, InteractionMode.AutomatedAction);
                    // ForestAstra repainted the original materials in this room. The variant brings its own.
                    foreach (var r in instance.GetComponentInChildren<BlockoutPoser>(true).Model.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var materials = new SerializedObject(r).FindProperty("m_Materials");
                        if (materials.prefabOverride)
                            PrefabUtility.RevertPropertyOverride(materials, InteractionMode.AutomatedAction);
                    }
                    changed = true;
                }
            }
            if (changed && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Failed to save {HeroineForest.ScenePath}.");
        }
    }
}
