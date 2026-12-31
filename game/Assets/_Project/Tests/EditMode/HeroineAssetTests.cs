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
        private const string SculptPath = "Assets/_Project/Forest/Heroine/Sculpt/HeroineSculpt.fbx";
        private const string SculptMaterialPath = "Assets/_Project/Forest/Heroine/Sculpt/HeroineSculpt.mat";
        private const string SculptNormalPath = "Assets/_Project/Forest/Heroine/Sculpt/HeroineSculpt_Normal.png";
        private const string SculptLook = "Heroine sculpt (AI)";
        private const string OriginalLook = "Princess (Phase 3D)";
        private const string IllustratedLook = "Illustrated (AI)";
        private const string IllustratedPrefix = "Assets/_Project/Forest/Heroine/Illustrated/";
        private const string IllustratedModel = IllustratedPrefix + "HeroineIllustrated.fbx";
        private const string DrawnFaceLook = "Drawn face (AI)";
        private const string DrawnFacePrefix = "Assets/_Project/Forest/Heroine/DrawnFace/";
        private const string DrawnFaceModel = DrawnFacePrefix + "HeroineDrawnFace.fbx";
        private const string DrawnFaceBody = "HeroineDrawnFaceBody";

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
            // Heroine looks only, so legacy PlayerPrefs cannot restore Knight/Duelist. The drawn face is the default.
            CollectionAssert.AreEqual(new[] { DrawnFaceLook, IllustratedLook, SculptLook, OriginalLook }, look.Looks.Select(l => l.Name));
            foreach (var l in look.Looks)
            {
                Assert.IsNotNull(l.Trail, l.Name);
                Assert.IsTrue(l.Trail.transform.IsChildOf(l.Model), $"{l.Name} trail belongs to its model");
            }
            Assert.IsTrue(look.Looks[0].Model.gameObject.activeSelf, "The default look is active in the prefab");
            foreach (var l in look.Looks.Skip(1))
                Assert.IsFalse(l.Model.gameObject.activeSelf, $"Only the default look is active in the prefab, not {l.Name}");
            Assert.AreEqual(look.Looks[0].Model, prefab.GetComponentInChildren<HunterPoser>(true).Model);

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "ForestHeroine.unity missing");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/ForestAstra.unity"), "ForestAstra preserved");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/ForestEncounter.unity"), "ForestEncounter preserved");

            // Shared EditorBuildSettings still starts in ForestEncounter and never silently adds ForestHeroine.
            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.AreEqual("Assets/_Project/Scenes/ForestEncounter.unity", buildScenes.FirstOrDefault());
        }

        [Test]
        public void HeroineSculptBonesSitOnTheHeroineJointsWithoutRotation()
        {
            var sculpt = AssetDatabase.LoadAssetAtPath<GameObject>(SculptPath);
            Assert.IsNotNull(sculpt, $"{SculptPath} is missing.");
            var skin = sculpt.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(skin, "The sculpt holds one skinned mesh");
            var heroine = LoadHeroine();

            var names = skin.bones.Select(b => b.name).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "Hips", "Spine", "Neck", "Head", "UpperArm.R", "Forearm.R", "Hand.R",
                "UpperArm.L", "Forearm.L", "Hand.L", "Thigh.R", "Shin.R", "Boot.R", "Thigh.L", "Shin.L", "Boot.L",
                "Ponytail", "Ponytail.Tip", "Mantle.Back" }, names);
            var root = sculpt.transform;
            foreach (var bone in skin.bones)
            {
                Assert.IsTrue(heroine.ContainsKey(bone.name), $"{bone.name} is not a Heroine.fbx joint");
                var offset = root.InverseTransformPoint(bone.position) - heroine[bone.name].root.InverseTransformPoint(heroine[bone.name].position);
                Assert.Less(offset.magnitude, 0.01f, $"{bone.name} is {offset.magnitude:F3} m from its joint");
                Assert.Less(Quaternion.Angle(root.rotation, bone.rotation), 0.5f, $"{bone.name} keeps a rest rotation");
            }

            // Every vertex follows the rig: weights sum to one on bones the sculpt has.
            var mesh = skin.sharedMesh;
            Assert.Greater(mesh.vertexCount, 10000, "The sculpt keeps its detail");
            Assert.AreEqual(skin.bones.Length, mesh.bindposeCount);
            var perVertex = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            Assert.AreEqual(mesh.vertexCount, perVertex.Length);
            for (int v = 0, w = 0; v < perVertex.Length; v++)
            {
                Assert.Greater(perVertex[v], 0, $"Vertex {v} has no bone");
                Assert.LessOrEqual(perVertex[v], 4, $"Vertex {v} has more than four bones");
                float sum = 0f;
                for (int k = 0; k < perVertex[v]; k++, w++)
                    sum += weights[w].weight;
                Assert.AreEqual(1f, sum, 0.01f, $"Vertex {v} weights");
            }

            // HunterPoser's hair and mantle springs swing the hanging ponytail and the back of the fused capelet.
            int Swinging(string bone, out float most)
            {
                int index = System.Array.IndexOf(names, bone);
                var mine = weights.Where(w => w.boneIndex == index).Select(w => w.weight).ToArray();
                most = mine.DefaultIfEmpty(0f).Max();
                return mine.Count(w => w > 0.05f);
            }
            Assert.Greater(Swinging("Ponytail", out _), 300, "The ponytail swings");
            Assert.Greater(Swinging("Ponytail.Tip", out _), 150, "The ponytail's end swings further");
            Assert.Greater(Swinging("Mantle.Back", out float mantleMost), 600, "The back of the capelet swings");
            Assert.LessOrEqual(mantleMost, 0.6f, "The capelet is fused to the body and only half follows the mantle joint");

            // The skin's transform may keep the file's axis conversion, so measure in the model's space.
            var toModel = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var heights = mesh.vertices.Select(p => toModel.MultiplyPoint3x4(p).y).ToArray();
            Assert.AreEqual(0f, heights.Min(), 0.01f, "The sculpt stands on the rig's foot plane");
            Assert.That(heights.Max(), Is.InRange(1.68f, 1.78f), "The sculpt is fitted to the rig's height");
        }

        [Test]
        public void HeroineSculptLookSkinsItsOwnJointsAtRest()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var look = prefab.GetComponentInChildren<HunterLook>(true);
            var model = look.Looks.First(l => l.Name == SculptLook).Model;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(1, skins.Length, "One skinned sculpt mesh");
            var skin = skins[0];
            Assert.AreEqual(SculptPath, AssetDatabase.GetAssetPath(skin.sharedMesh));
            Assert.AreEqual(SculptMaterialPath, AssetDatabase.GetAssetPath(skin.sharedMaterial));
            Assert.AreEqual("AIGC/Heroine Surface", skin.sharedMaterial.shader.name);
            Assert.IsNotNull(skin.sharedMaterial.GetTexture("_BaseMap"), "Painted albedo");
            var normal = skin.sharedMaterial.GetTexture("_BumpMap");
            Assert.AreEqual(SculptNormalPath, AssetDatabase.GetAssetPath(normal), "Baked normal map");
            var normalImport = (TextureImporter)AssetImporter.GetAtPath(SculptNormalPath);
            Assert.AreEqual(TextureImporterType.NormalMap, normalImport.textureType);
            Assert.IsFalse(normalImport.sRGBTexture, "Normals are linear");
            Assert.That(skin.sharedMaterial.GetFloat("_BumpScale"), Is.InRange(0.5f, 1.2f), "Baked folds show");
            Assert.AreEqual("Hips", skin.rootBone.name);

            // The bones are this look's own joints, which HunterPoser drives, and at rest they reproduce the mesh.
            var bindposes = skin.sharedMesh.bindposes;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                var bone = skin.bones[i];
                Assert.IsTrue(bone.IsChildOf(model), $"{bone.name} belongs to the sculpt look");
                var atRest = bone.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (int k = 0; k < 16; k++)
                    Assert.AreEqual(bindposes[i][k], atRest[k], 1e-3f, $"{bone.name} bind pose element {k}");
            }

            // Only the sculpt, the saber and the scabbard show. The original's rigid body meshes stay hidden.
            var shown = model.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.enabled && r.GetComponent<BladeTrail>() == null).ToArray();
            bool Within(Renderer r, string part)
            {
                for (var t = r.transform; t != model && t != null; t = t.parent)
                {
                    if (t.name == part)
                        return true;
                }
                return false;
            }
            foreach (var r in shown)
                Assert.IsTrue(Within(r, "Saber") || Within(r, "Scabbard"), $"{r.name} should be hidden on the sculpt look");
            Assert.IsTrue(shown.Any(r => Within(r, "Saber")), "The saber stays");
            Assert.IsTrue(shown.Any(r => Within(r, "Scabbard")), "The scabbard stays");
        }

        [Test]
        public void HeroineIllustratedLookDrawsItsBodyAndItsMantleWithTheirOwnMaterials(
            [Values(IllustratedLook, DrawnFaceLook)] string lookName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var looks = prefab.GetComponentInChildren<HunterLook>(true).Looks;
            var model = looks.First(l => l.Name == lookName).Model;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool drawn = lookName == DrawnFaceLook;
            string body = drawn ? DrawnFaceBody : "HeroineIllustratedBody";
            CollectionAssert.AreEquivalent(new[] { body, "HeroineTrailing" }, skins.Select(s => s.sharedMesh.name));
            foreach (var skin in skins)
            {
                string name = skin.sharedMesh.name;
                // Both looks wear the same mantle and ponytail.
                bool own = drawn && name == body;
                string prefix = own ? DrawnFacePrefix : IllustratedPrefix;
                Assert.AreEqual(own ? DrawnFaceModel : IllustratedModel, AssetDatabase.GetAssetPath(skin.sharedMesh), name);
                Assert.AreEqual(1, skin.sharedMesh.subMeshCount, $"{name}: a second material draws only the last submesh");
                var bindposes = skin.sharedMesh.bindposes;
                for (int i = 0; i < skin.bones.Length; i++)
                {
                    var bone = skin.bones[i];
                    Assert.IsTrue(bone.IsChildOf(model), $"{bone.name} belongs to the illustrated look");
                    var atRest = bone.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                    for (int k = 0; k < 16; k++)
                        Assert.AreEqual(bindposes[i][k], atRest[k], 1e-3f, $"{name}: {bone.name} bind pose element {k}");
                }

                // The paint first, then the ink line as a second draw of the same mesh.
                CollectionAssert.AreEqual(new[] { "AIGC/Heroine Illustrated", "AIGC/Heroine Ink" }, skin.sharedMaterials.Select(m => m.shader.name));
                string maps = own ? "HeroineDrawnFace" : name == "HeroineTrailing" ? "HeroineTrailing" : "HeroineIllustrated";
                foreach (var (property, file) in new[] { ("_BaseMap", $"{maps}_Lit.png"), ("_ShadeMap", $"{maps}_Shade.png") })
                {
                    string path = AssetDatabase.GetAssetPath(skin.sharedMaterials[0].GetTexture(property));
                    Assert.AreEqual(prefix + file, path);
                    Assert.IsTrue(((TextureImporter)AssetImporter.GetAtPath(path)).sRGBTexture, $"{file} holds colours");
                }
                Assert.AreEqual(own, skin.sharedMaterials[0].IsKeywordEnabled("_FACE_CARD"), $"{name}: only the flat face gets a drawing");
                Assert.AreEqual(own, skin.sharedMaterials[1].GetFloat("_FaceSoftness") > 0f, $"{name}: only the drawn face has a softer line");
                Assert.AreEqual(prefix + $"{maps}_Shade.png", AssetDatabase.GetAssetPath(skin.sharedMaterials[1].GetTexture("_BaseMap")), "Ink colour");
            }

            // The saber and scabbard are drawn the same way, and nothing else of the original model shows.
            var shown = model.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.enabled && r.GetComponent<BladeTrail>() == null).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Saber", "Scabbard" }, shown.Select(r => r.name));
            foreach (var mat in shown.SelectMany(r => r.sharedMaterials))
            {
                Assert.AreEqual("AIGC/Heroine Illustrated", mat.shader.name);
                Assert.IsNotNull(mat.GetTexture("_BaseMap"), mat.name);
            }

            // CombatFeedback flashes white (1, 1, 1), which the shaders tell apart from the resting tint.
            foreach (var mat in skins.SelectMany(s => s.sharedMaterials).Concat(shown.SelectMany(r => r.sharedMaterials)))
                Assert.Less(mat.GetColor("_BaseColor").maxColorComponent, 0.99f, $"{mat.name} rests below the flash");
        }

        /// <summary>
        /// Below the collar every point of the body and of the mantle has a twin on the other side. The generated body had a
        /// lump for a left hand and a pouch on one hip only, up to 9 cm apart.
        /// </summary>
        [TestCase("HeroineIllustratedBody")]
        [TestCase("HeroineTrailing")]
        public void HerTwoSidesMatchBelowTheCollar(string part)
        {
            const float Collar = 1.40f, Cell = 0.02f, Near = 0.004f;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(IllustratedModel);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s => s.sharedMesh.name == part);
            // The locks of the ponytail hang below the collar too, each in its own way.
            var weights = skin.sharedMesh.boneWeights;
            var points = skin.sharedMesh.vertices.Where((_, i) => !skin.bones[weights[i].boneIndex0].name.StartsWith("Hair."))
                .Select(p => model.transform.InverseTransformPoint(skin.transform.TransformPoint(p))).Where(p => p.y <= Collar).ToArray();
            Assert.Greater(points.Length, 1000);
            static Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / Cell);
            var cells = points.ToLookup(Key);
            int alone = 0;
            for (int i = 0; i < points.Length; i += 3)
            {
                var twin = new Vector3(points[i].x, points[i].y, -points[i].z);
                var key = Key(twin);
                bool found = false;
                for (int n = 0; n < 27 && !found; n++)
                    found = cells[key + new Vector3Int(n % 3 - 1, n / 3 % 3 - 1, n / 9 - 1)].Any(p => (p - twin).sqrMagnitude < Near * Near);
                if (!found)
                    alone++;
            }
            Assert.Less(alone, points.Length / 3 * 0.005f, $"{alone} points have no twin");
        }

        /// <summary>
        /// The alpha of the lit maps keeps the rim light off the cloth of the mantle, which it turned pink, and leaves it on
        /// the ponytail.
        /// </summary>
        [Test]
        public void TheRimLightLeavesTheMantleOut([Values(IllustratedLook, DrawnFaceLook)] string lookName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var model = prefab.GetComponentInChildren<HunterLook>(true).Looks.First(l => l.Name == lookName).Model;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string path = AssetDatabase.GetAssetPath(skin.sharedMaterials[0].GetTexture("_BaseMap"));
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsTrue(importer.DoesSourceTextureHaveAlpha(), path);
                Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource, path);
                Assert.IsFalse(importer.alphaIsTransparency, $"{path}: transparent texels would lose their colour");
                var paint = new Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(paint.LoadImage(System.IO.File.ReadAllBytes(path)));
                    var mesh = skin.sharedMesh;
                    var uvs = mesh.uv;
                    var weights = mesh.boneWeights;
                    float Share(System.Func<string, bool> bone)
                    {
                        var picked = Enumerable.Range(0, uvs.Length).Where(i => weights[i].weight0 > 0.5f && bone(skin.bones[weights[i].boneIndex0].name));
                        return picked.Average(i => paint.GetPixelBilinear(uvs[i].x, uvs[i].y).a);
                    }
                    if (mesh.name == "HeroineTrailing")
                    {
                        Assert.Less(Share(b => b.StartsWith("Mantle.")), 0.02f, "The mantle");
                        Assert.Greater(Share(b => b.StartsWith("Hair.")), 0.98f, "The ponytail");
                    }
                    else
                    {
                        Assert.Greater(Share(b => b == "Head"), 0.95f, "Her head");
                        Assert.Greater(Share(b => b is "Boot.R" or "Shin.R"), 0.98f, "Her legs");
                        Assert.Less(Share(b => b == "Spine"), 0.8f, "The capelet over her chest and shoulders is left out");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(paint);
                }
            }
        }

        [Test]
        public void TheIllustratedMantleAndPonytailHangOnTheirOwnChains([Values(IllustratedLook, DrawnFaceLook)] string lookName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var looks = prefab.GetComponentInChildren<HunterLook>(true).Looks;
            var model = looks.First(l => l.Name == lookName).Model;
            string body = lookName == DrawnFaceLook ? DrawnFaceBody : "HeroineIllustratedBody";
            var joints = RigMath.Index(model);
            foreach (var (chain, parent) in new[] { ("Mantle", "Spine"), ("Hair", "Head") })
            {
                Assert.AreEqual(parent, joints[$"{chain}.1"].parent.name);
                for (int i = 1; i <= 5; i++)
                {
                    var link = joints[$"{chain}.{i}"];
                    Assert.Less(Quaternion.Angle(link.localRotation, Quaternion.identity), 0.1f, $"{link.name} rests without a turn");
                    if (i == 1)
                        continue;
                    Assert.AreEqual($"{chain}.{i - 1}", link.parent.name);
                    Assert.Less(link.position.y, link.parent.position.y - 0.05f, $"{link.name} hangs below the link above");
                }
                Assert.IsFalse(joints.ContainsKey($"{chain}.6"), "Five links");
            }
            // The older looks do not have them, so HunterPoser keeps its older springs there.
            foreach (var other in looks.Where(l => l.Name is SculptLook or OriginalLook))
                Assert.IsFalse(RigMath.Index(other.Model).ContainsKey("Mantle.1"), other.Name);

            // The new pieces swing on every link. The body does not follow them or the old swing joints.
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            float Most(string mesh, string bone)
            {
                var skin = skins.First(s => s.sharedMesh.name == mesh);
                int index = System.Array.FindIndex(skin.bones, b => b.name == bone);
                return index < 0 ? 0f : skin.sharedMesh.GetAllBoneWeights().Where(w => w.boneIndex == index).Select(w => w.weight).DefaultIfEmpty(0f).Max();
            }
            foreach (var link in new[] { "Mantle", "Hair" }.SelectMany(c => Enumerable.Range(1, 5).Select(i => $"{c}.{i}")))
            {
                Assert.Greater(Most("HeroineTrailing", link), 0.4f, $"{link} moves the cloth or the hair");
                Assert.Less(Most(body, link), 0.01f, $"{link} must not pull the body");
            }
            foreach (var old in new[] { "Ponytail", "Ponytail.Tip", "Mantle.Back" })
                Assert.Less(Most(body, old), 0.01f, $"{old} belongs to the fused look");

            // The mantle covers the back from the shoulders to the thighs, and the ponytail starts at the crown.
            var trailing = skins.First(s => s.sharedMesh.name == "HeroineTrailing");
            var toModel = model.worldToLocalMatrix * trailing.transform.localToWorldMatrix;
            var heights = trailing.sharedMesh.vertices.Select(p => toModel.MultiplyPoint3x4(p).y).ToArray();
            Assert.That(heights.Min(), Is.InRange(0.55f, 0.75f), "The hem");
            Assert.That(heights.Max(), Is.InRange(1.55f, 1.8f), "The top of the ponytail");
        }

        [TestCase(SculptPath, null)]
        [TestCase(IllustratedModel, "HeroineIllustratedBody")]
        [TestCase(DrawnFaceModel, DrawnFaceBody)]
        public void SculptedBodiesCarrySmoothedNormals(string model, string part)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(model).GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Select(s => s.sharedMesh).FirstOrDefault(m => part == null || m.name == part);
            Assert.IsNotNull(mesh, $"{model} has no {part}");
            var smooth = new List<Vector3>();
            mesh.GetUVs(3, smooth);
            Assert.AreEqual(mesh.vertexCount, smooth.Count, "One smoothed normal per vertex");
            foreach (var n in smooth)
                Assert.AreEqual(1f, n.magnitude, 1e-3f);
            // In tangent space +Z is the vertex's own normal. The copy differs by the small bumps, not by the form.
            var turned = smooth.Select(n => Mathf.Acos(Mathf.Clamp(n.z, -1f, 1f)) * Mathf.Rad2Deg).OrderBy(a => a).ToArray();
            Assert.That(turned[turned.Length / 2], Is.InRange(2f, 25f), "Median turn in degrees");

            // Vertices split along a UV seam share a position, so they must share the smoothed normal too.
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            Vector3 InMeshSpace(int i)
            {
                // As in HeroineIllustrated.hlsl.
                var t = Vector3.ProjectOnPlane(tangents[i], normals[i]).normalized;
                return t * smooth[i].x + Vector3.Cross(normals[i], t) * (tangents[i].w * smooth[i].y) + normals[i] * smooth[i].z;
            }
            var first = new Dictionary<Vector3, Vector3>();
            int seams = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (first.TryGetValue(vertices[i], out var other))
                {
                    seams++;
                    Assert.Less(Vector3.Angle(other, InMeshSpace(i)), 1f, $"Vertex {i} at {vertices[i]} breaks the shading at a seam");
                }
                else
                    first[vertices[i]] = InMeshSpace(i);
            }
            Assert.Greater(seams, 1000, "The sculpt has UV seams to check");
        }

        /// <summary>Points of a body in the space of its model file: forward, up, side.</summary>
        private static Vector3[] InModel(GameObject model, SkinnedMeshRenderer skin) =>
            skin.sharedMesh.vertices.Select(p => model.transform.InverseTransformPoint(skin.transform.TransformPoint(p))).ToArray();

        /// <summary>
        /// The drawing of her face has its own frame around the head, shows only on the front of the head, and both eyes land
        /// where the mesh has a face. The skin under it is flat.
        /// </summary>
        [Test]
        public void TheFaceCardLiesOnFlatSkinInsideTheHairline()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(DrawnFaceModel);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Assert.AreEqual(DrawnFaceBody, skin.sharedMesh.name);
            var material = AssetDatabase.LoadAssetAtPath<Material>(DrawnFacePrefix + "HeroineDrawnFace.mat");
            Assert.AreEqual(DrawnFacePrefix + "HeroineFaceCard.png", AssetDatabase.GetAssetPath(material.GetTexture("_FaceMap")));
            var importer = (TextureImporter)AssetImporter.GetAtPath(DrawnFacePrefix + "HeroineFaceCard.png");
            Assert.IsTrue(importer.sRGBTexture, "The card holds colours");
            Assert.IsTrue(importer.alphaIsTransparency, "Its empty parts carry the colours beside them");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, "One face, not a row of them");

            var points = InModel(model, skin);
            var uv = skin.sharedMesh.uv;
            var card = skin.sharedMesh.uv2;
            Assert.AreEqual(points.Length, card.Length, "A place on the card for every point");
            Texture2D lit = new(2, 2), shade = new(2, 2), drawing = new(2, 2);
            try
            {
                foreach (var (texture, file) in new[] { (lit, "HeroineDrawnFace_Lit.png"), (shade, "HeroineDrawnFace_Shade.png"), (drawing, "HeroineFaceCard.png") })
                    Assert.IsTrue(texture.LoadImage(System.IO.File.ReadAllBytes(DrawnFacePrefix + file)), file);
                int onFace = 0, inked = 0, skinned = 0;
                float darkest = 1f, brightest = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    // Her left is +Z here, and the card grows toward it.
                    var expected = new Vector2(0.5f + Mathf.Atan2(p.z, p.x - 0.09f) / (150f * Mathf.Deg2Rad), (p.y - 1.49f) / 0.20f);
                    if (Mathf.Abs(expected.x - 0.5f) < 0.45f && Mathf.Abs(expected.y - 0.5f) < 0.5f && p.x > 0.09f)
                        Assert.Less((expected - card[i]).magnitude, 2e-3f, $"Vertex {i} sits elsewhere on the card");
                    if (shade.GetPixelBilinear(uv[i].x, uv[i].y).a < 0.99f)
                        continue;
                    onFace++;
                    Assert.Greater(p.x, 0.05f, "No drawing on her ears or the back of her head");
                    Assert.That(p.y, Is.InRange(1.48f, 1.70f), "No drawing on her clothes");
                    if (card[i].x is > 0f and < 1f && card[i].y is > 0f and < 1f && drawing.GetPixelBilinear(card[i].x, card[i].y).a > 0.5f)
                        inked++;
                    // Between her cheeks, from the chin to the brows, all is skin.
                    if (Mathf.Abs(p.z) > 0.06f || p.y is < 1.50f or > 1.60f)
                        continue;
                    skinned++;
                    float light = lit.GetPixelBilinear(uv[i].x, uv[i].y).grayscale;
                    darkest = Mathf.Min(darkest, light);
                    brightest = Mathf.Max(brightest, light);
                }
                Assert.Greater(onFace, 400, "She has a face");
                Assert.Greater(inked, 100, "And the drawing lands on it");
                Assert.Greater(skinned, 100, "Points between her cheeks");
                Assert.Less(brightest - darkest, 0.05f, "No paint is left under the drawing");

                // The middle of each iris, on the skin beside her nose.
                foreach (int side in new[] { 1, -1 })
                {
                    var eye = new Vector2(0.5f + side * 40f / (150f * Mathf.Deg2Rad * 83f), (1.581f - 1.49f) / 0.20f);
                    Assert.Greater(drawing.GetPixelBilinear(eye.x, eye.y).a, 0.95f, "An eye is drawn there");
                    int near = Enumerable.Range(0, points.Length).Where(i => points[i].x > 0.1f).OrderBy(i => (card[i] - eye).sqrMagnitude).First();
                    Assert.Less((card[near] - eye).magnitude, 0.06f, "The mesh has a point at the eye");
                    Assert.Greater(shade.GetPixelBilinear(uv[near].x, uv[near].y).a, 0.99f, "The eye is on her face and not under her hair");
                }
            }
            finally
            {
                foreach (var texture in new[] { lit, shade, drawing })
                    Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// The second body differs from the illustrated one only on the front of the head. There the shading follows a ball,
        /// so the edge of the shadow does not wander over the bumps of the sculpt.
        /// </summary>
        [Test]
        public void TheDrawnFaceChangesOnlyTheFrontOfTheHead()
        {
            var before = AssetDatabase.LoadAssetAtPath<GameObject>(IllustratedModel);
            var after = AssetDatabase.LoadAssetAtPath<GameObject>(DrawnFaceModel);
            var old = InModel(before, before.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s => s.sharedMesh.name == "HeroineIllustratedBody"));
            var skin = after.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var points = InModel(after, skin);
            static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 5000f);
            var known = new HashSet<Vector3Int>(old.Select(Key));
            bool Known(Vector3 p) => Enumerable.Range(0, 27).Any(n => known.Contains(Key(p) + new Vector3Int(n % 3 - 1, n / 3 % 3 - 1, n / 9 - 1)));
            int moved = 0;
            foreach (var p in points.Where(p => !Known(p)))
            {
                moved++;
                Assert.That(p.y, Is.InRange(1.49f, 1.64f), "Only between her chin and her hairline");
                Assert.Greater(p.x, 0.1f, "Only on the front");
                Assert.Less(Mathf.Abs(p.z), 0.09f, "Only on the front");
            }
            Assert.That(moved, Is.InRange(100, 1000), "The nose, the mouth, the chin and the tips of two locks");

            var tip = points.Where(p => Mathf.Abs(p.z) < 0.01f && p.y is > 1.54f and < 1.58f).Max(p => p.x);
            var cheek = points.Where(p => Mathf.Abs(p.z) is > 0.02f and < 0.03f && p.y is > 1.55f and < 1.57f).Max(p => p.x);
            Assert.That(tip - cheek, Is.InRange(0.008f, 0.022f), "A small nose, but a nose");

            var smooth = new List<Vector3>();
            skin.sharedMesh.GetUVs(3, smooth);
            var normals = skin.sharedMesh.normals;
            var tangents = skin.sharedMesh.tangents;
            var toModel = after.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                if (p.x < 0.12f || p.y is < 1.53f or > 1.61f)
                    continue;
                var t = Vector3.ProjectOnPlane(tangents[i], normals[i]).normalized;
                var n = t * smooth[i].x + Vector3.Cross(normals[i], t) * (tangents[i].w * smooth[i].y) + normals[i] * smooth[i].z;
                var ball = new Vector3(p.x - 0.06f, (p.y - 1.57f) * 0.6f, p.z);
                Assert.Less(Vector3.Angle(toModel.MultiplyVector(n), ball), 25f, $"The light on her face is calm at {p}");
            }
        }

        [Test]
        public void HunterLookCanBePinnedFromTheCommandLine()
        {
            Assert.AreEqual(IllustratedLook, HunterLook.FromCommandLine(new[] { "AIGC.exe", "-hunter-look", IllustratedLook }));
            Assert.IsNull(HunterLook.FromCommandLine(new[] { "AIGC.exe", "-hunter-look" }), "No name");
            Assert.IsNull(HunterLook.FromCommandLine(new[] { "AIGC.exe" }));
        }
    }
}
