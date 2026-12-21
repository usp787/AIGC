using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AIGC.Tests
{
    /// <summary>
    /// Edit Mode verification for the Phase 3D playable heroine model, UVs, textures, materials, prefab and scene isolation.
    /// </summary>
    public class HeroineAssetTests
    {
        private const string ModelPath = "Assets/_Project/Forest/Heroine/Models/Heroine.fbx";
        private const string KnightPath = "Assets/_Project/Forest/Models/KnightOpus.fbx";
        private const string PrefabPath = "Assets/_Project/Forest/Heroine/Heroine.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/ForestHeroine.unity";
        private const string MaterialsPrefix = "Assets/_Project/Forest/Heroine/Materials/";

        private static Dictionary<string, Transform> LoadHeroine()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Assert.IsNotNull(asset, $"{ModelPath} is missing.");
            return RigMath.Index(asset.transform);
        }

        private static Vector3 At(Dictionary<string, Transform> rig, string joint)
        {
            Assert.IsTrue(rig.TryGetValue(joint, out var t), $"Missing joint {joint}");
            return t.position;
        }

        [Test]
        public void HeroineMatchesHunterSkeletonFeetAndAddsMantleAndHighPonytail()
        {
            var heroine = LoadHeroine();
            var knight = RigMath.Index(AssetDatabase.LoadAssetAtPath<GameObject>(KnightPath).transform);

            foreach (var joint in new[]
                     {
                         "Hips", "Spine", "Neck", "Head", "Headwear",
                         "UpperArm.R", "Forearm.R", "Hand.R", "UpperArm.L", "Forearm.L", "Hand.L",
                         "Thigh.R", "Shin.R", "Boot.R", "Thigh.L", "Shin.L", "Boot.L",
                         "CoatTail.Front", "CoatTail.Back", "Scabbard", "Saber.Holster", "Saber", "Saber.Tip",
                         "Mantle.Back", "Mantle.Tail", "Ponytail", "Ponytail.Tip"
                     })
                Assert.IsTrue(heroine.ContainsKey(joint), $"Missing joint {joint}");

            // Legs and ground plane match the existing hunter skeleton within 1 mm.
            foreach (var joint in new[] { "Hips", "Thigh.R", "Shin.R", "Boot.R", "Thigh.L", "Shin.L", "Boot.L" })
                Assert.Less((At(heroine, joint) - At(knight, joint)).magnitude, 1e-3f, joint);

            // Faces +X with right side toward camera (-Z) and identity rest rotations.
            Assert.Less(At(heroine, "UpperArm.R").z, -0.05f, "Right arm on camera side");
            Assert.Greater(At(heroine, "UpperArm.L").z, 0.05f, "Left arm on far side");
            Assert.Greater(At(heroine, "Saber.Tip").x - At(heroine, "Hand.R").x, 0.6f, "Saber extends along +X");

            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).transform;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var rel = Quaternion.Inverse(root.rotation) * t.rotation;
                Assert.Less(Quaternion.Angle(rel, Quaternion.identity), 0.5f, $"{t.name} local rotation {rel.eulerAngles}");
                Assert.Less((t.lossyScale - Vector3.one).magnitude, 0.001f, $"{t.name} scale {t.lossyScale}");
            }

            float top = heroine.Values.SelectMany(t => t.GetComponents<MeshRenderer>()).Max(r => r.bounds.max.y);
            Assert.That(top, Is.InRange(1.68f, 1.82f), "Heroine overall height fits the capsule");
            Assert.IsNotNull(heroine["Headwear"].GetComponent<MeshRenderer>(), "Headwear holds the hair crown mesh");
            Assert.AreEqual("Spine", heroine["Mantle.Back"].parent.name);
            Assert.AreEqual("Mantle.Back", heroine["Mantle.Tail"].parent.name);
            Assert.AreEqual("Head", heroine["Ponytail"].parent.name);
            Assert.AreEqual("Ponytail", heroine["Ponytail.Tip"].parent.name);
            Assert.Greater(At(heroine, "Ponytail").y, At(heroine, "Head").y + 0.08f, "High ponytail attaches at upper-back crown");
            Assert.AreEqual("Hips", heroine["Scabbard"].parent.name);
            Assert.AreEqual("Scabbard", heroine["Saber.Holster"].parent.name);
            Assert.Greater(At(heroine, "Scabbard").z, 0.12f, "Scabbard hangs on the left waist belt (+Z)");
        }

        [Test]
        public void HeroineCoatTailsClearThighsAtRest()
        {
            var rig = LoadHeroine();
            const float band = 0.02f;
            foreach (var side in new[] { "Thigh.L", "Thigh.R" })
            {
                Vector3 pivot = At(rig, side), knee = At(rig, side.Replace("Thigh", "Shin"));
                float Radial(Vector3 p) => new Vector2(p.x - pivot.x, p.z - pivot.z).magnitude;
                var thigh = rig[side].GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => rig[side].TransformPoint(v)).ToArray();
                float ThighRadius(float y) => thigh.Where(p => Mathf.Abs(p.y - y) < band).Select(Radial).DefaultIfEmpty(0f).Max();

                foreach (var tail in new[] { "CoatTail.Front", "CoatTail.Back" })
                {
                    float worst = float.PositiveInfinity;
                    foreach (var v in rig[tail].GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        var p = rig[tail].TransformPoint(v);
                        if (p.y > knee.y && p.y < pivot.y)
                            worst = Mathf.Min(worst, Radial(p) - ThighRadius(p.y));
                    }
                    Assert.Greater(worst, 0.002f, $"{tail} cuts into {side}");
                }
            }
        }

        [Test]
        public void HeroineMeshesCarryRealUVsAndDualFaceMantleMapping()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var filters = asset.GetComponentsInChildren<MeshFilter>(true);
            Assert.Greater(filters.Length, 10, "Heroine has articulated joint meshes");

            foreach (var mf in filters)
            {
                var mesh = mf.sharedMesh;
                Assert.IsNotNull(mesh, mf.name);
                var uvs = mesh.uv;
                Assert.AreEqual(mesh.vertexCount, uvs.Length, $"{mf.name} missing UV0");
                float minU = uvs.Min(p => p.x), maxU = uvs.Max(p => p.x);
                float minV = uvs.Min(p => p.y), maxV = uvs.Max(p => p.y);
                Assert.Greater(maxU - minU, 0.01f, $"{mf.name} degenerate U span");
                Assert.Greater(maxV - minV, 0.01f, $"{mf.name} degenerate V span");
                Assert.GreaterOrEqual(minU, -0.01f, $"{mf.name} U below 0");
                Assert.LessOrEqual(maxU, 1.01f, $"{mf.name} U above 1");
                Assert.GreaterOrEqual(minV, -0.01f, $"{mf.name} V below 0");
                Assert.LessOrEqual(maxV, 1.01f, $"{mf.name} V above 1");
            }

            // Dual-face mantle check: both outer russet wool (U < 0.48) and inner striped lining (U > 0.52) are mapped!
            var rig = RigMath.Index(asset.transform);
            foreach (var part in new[] { "Mantle.Back", "Mantle.Tail" })
            {
                var uvs = rig[part].GetComponent<MeshFilter>().sharedMesh.uv;
                Assert.IsTrue(uvs.Any(p => p.x < 0.48f), $"{part} missing outer russet wool UV island");
                Assert.IsTrue(uvs.Any(p => p.x > 0.52f), $"{part} missing inner striped lining UV island");
            }
        }

        [Test]
        public void HeroineMaterialsUseUVColorShaderWithRealTextures()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var seen = new HashSet<Material>();
            foreach (var r in asset.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var mat in r.sharedMaterials)
                {
                    Assert.IsNotNull(mat, r.name);
                    StringAssert.StartsWith(MaterialsPrefix, AssetDatabase.GetAssetPath(mat), r.name);
                    seen.Add(mat);
                }
            }

            Assert.AreEqual(5, seen.Count, "Expected five dedicated UV-mapped heroine materials");
            foreach (var mat in seen)
            {
                Assert.AreEqual("AIGC/Heroine Surface", mat.shader.name, $"{mat.name} shader");
                var baseMap = mat.GetTexture("_BaseMap") as Texture2D;
                var bumpMap = mat.GetTexture("_BumpMap") as Texture2D;
                Assert.IsNotNull(baseMap, $"{mat.name} missing _BaseMap");
                Assert.IsNotNull(bumpMap, $"{mat.name} missing _BumpMap");
                Assert.GreaterOrEqual(baseMap.width, 512, $"{mat.name} _BaseMap resolution");
                var albImporter = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(baseMap)) as TextureImporter;
                var nrmImporter = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(bumpMap)) as TextureImporter;
                Assert.IsTrue(albImporter != null && albImporter.sRGBTexture, $"{mat.name} albedo must be sRGB");
                Assert.IsTrue(nrmImporter != null && nrmImporter.textureType == TextureImporterType.NormalMap && !nrmImporter.sRGBTexture,
                    $"{mat.name} normal map must be linear NormalMap");
            }
        }

        [Test]
        public void HeroinePrefabAndSceneStayIsolatedFromLegacyAssets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "Heroine.prefab missing");
            var capsule = prefab.GetComponent<CapsuleCollider2D>();
            Assert.IsNotNull(capsule);
            Assert.AreEqual(0.8f, capsule.size.x, 1e-3f);
            Assert.AreEqual(1.64f, capsule.size.y, 1e-3f);

            var look = prefab.GetComponentInChildren<HunterLook>(true);
            Assert.IsNotNull(look);
            Assert.AreEqual(1, look.Looks.Length, "Single look prevents legacy PlayerPrefs from restoring Knight/Duelist");
            Assert.AreEqual("Princess (Phase 3D)", look.Looks[0].Name);
            Assert.IsNotNull(look.Looks[0].Trail);

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "ForestHeroine.unity missing");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/ForestAstra.unity"), "ForestAstra preserved");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/ForestEncounter.unity"), "ForestEncounter preserved");

            // Shared EditorBuildSettings still starts in ForestEncounter and never silently adds ForestHeroine.
            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.AreEqual("Assets/_Project/Scenes/ForestEncounter.unity", buildScenes.FirstOrDefault());
        }
    }
}
