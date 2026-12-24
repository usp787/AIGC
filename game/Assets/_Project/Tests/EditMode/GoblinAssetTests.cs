using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AIGC.Tests
{
    /// <summary>
    /// The illustrated goblins: one skin per goblin on the joints of the saved prefabs, weapons that stay separate, and
    /// variants that only ForestHeroine uses.
    /// </summary>
    public class GoblinAssetTests
    {
        private const string Folder = "Assets/_Project/Forest/Goblins/";
        private const string Source = "Assets/_Project/Forest/Prefabs/";
        private static readonly string[] Weapons = { "Cleaver", "Bow", "BowLimb.Upper", "BowLimb.Lower", "NockedArrow", "String.Upper", "String.Lower" };

        private static GameObject Variant(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}{name}Illustrated.prefab");
            Assert.IsNotNull(prefab, "Run Tools > AIGC > Heroine > Install Illustrated Goblins.");
            return prefab;
        }

        [TestCase("GoblinBlade")]
        [TestCase("GoblinArcher")]
        public void TheSkinSitsOnTheOriginalJoints(string goblin)
        {
            var prefab = Variant(goblin);
            var model = prefab.GetComponentInChildren<BlockoutPoser>(true).Model;
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Assert.AreEqual($"{Folder}{goblin}Illustrated.fbx", AssetDatabase.GetAssetPath(skin.sharedMesh));
            Assert.AreEqual(1, skin.sharedMesh.subMeshCount, "A second material draws only the last submesh");
            CollectionAssert.AreEqual(new[] { "AIGC/Heroine Illustrated", "AIGC/Heroine Ink" }, skin.sharedMaterials.Select(m => m.shader.name));
            CollectionAssert.IsSubsetOf(new[] { "Hips", "Spine", "Head", "UpperArm.R", "Forearm.R", "Hand.R", "UpperArm.L", "Forearm.L", "Hand.L",
                "Thigh.R", "Shin.R", "Foot.R", "Thigh.L", "Shin.L", "Foot.L", "Loincloth.Front", "Loincloth.Back" }, skin.bones.Select(b => b.name).ToArray());

            var bindposes = skin.sharedMesh.bindposes;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                Assert.IsTrue(skin.bones[i].IsChildOf(model), skin.bones[i].name);
                var atRest = skin.bones[i].worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (int k = 0; k < 16; k++)
                    Assert.AreEqual(bindposes[i][k], atRest[k], 1e-3f, $"{skin.bones[i].name} bind pose element {k}");
            }

            // The skin fills the space of the body it replaces: same height, same feet.
            var toModel = model.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var points = skin.sharedMesh.vertices.Select(p => toModel.MultiplyPoint3x4(p)).ToArray();
            var body = model.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => !r.enabled && r.GetComponent<MeshFilter>().sharedMesh != null)
                .SelectMany(r => r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => model.InverseTransformPoint(r.transform.TransformPoint(v)))).ToArray();
            Assert.AreEqual(body.Max(p => p.y), points.Max(p => p.y), 0.06f, "Height");
            Assert.AreEqual(body.Min(p => p.y), points.Min(p => p.y), 0.03f, "The feet stand on the same ground");
            Assert.AreEqual(body.Max(p => p.x), points.Max(p => p.x), 0.08f, "Reach forward");
        }

        [TestCase("GoblinBlade", 1)]
        [TestCase("GoblinArcher", 6)]
        public void OnlyTheSkinAndTheWeaponsShow(string goblin, int weapons)
        {
            var prefab = Variant(goblin);
            var model = prefab.GetComponentInChildren<BlockoutPoser>(true).Model;
            var shown = model.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.GetComponent<BladeTrail>() == null).ToArray();
            Assert.AreEqual(weapons, shown.Length);
            CollectionAssert.IsSubsetOf(shown.Select(r => r.name), Weapons);
            foreach (var r in shown)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                StringAssert.StartsWith($"{Folder}Meshes/", AssetDatabase.GetAssetPath(mesh), r.name);
                Assert.AreEqual(1, mesh.subMeshCount, r.name);
                Assert.AreEqual(r.name.StartsWith("String") ? 1 : 2, r.sharedMaterials.Length, $"{r.name}: strings are thinner than an ink line");
                Assert.AreEqual(1f, r.sharedMaterials[0].GetFloat("_TintReplaces"), $"{r.name} shows the attack warning");

                // Same shape and place as the original.
                var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r).GetComponent<MeshFilter>().sharedMesh;
                Assert.Less((mesh.bounds.center - original.bounds.center).magnitude, 1e-4f, r.name);
                Assert.Less((mesh.bounds.size - original.bounds.size).magnitude, 1e-4f, r.name);
                Assert.AreEqual(Enumerable.Range(0, original.subMeshCount).Sum(s => (int)original.GetIndexCount(s)), (int)mesh.GetIndexCount(0), r.name);

                // Colours come from the flat strip at the bottom of the maps.
                Assert.IsTrue(mesh.uv.All(uv => uv.y > 0f && uv.y < 0.06f && uv.x > 0f && uv.x < 1f), $"{r.name} swatches");
            }
            Assert.IsTrue(model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_TintReplaces"))
                .All(m => m.GetColor("_BaseColor").maxColorComponent < 0.99f), "Every material rests below the hit flash");

            // The warning goes to the same parts as before.
            var feedback = prefab.GetComponent<CombatFeedback>();
            CollectionAssert.AreEquivalent(shown, feedback.TintTargets);
        }

        [TestCase("GoblinBlade")]
        [TestCase("GoblinArcher")]
        [TestCase("Arrow")]
        public void VariantsKeepTheGameplayOfTheOriginals(string name)
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>($"{Source}{name}.prefab");
            var variant = Variant(name);
            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(variant));
            Assert.AreEqual(original, PrefabUtility.GetCorrespondingObjectFromSource(variant));
            foreach (var type in new[] { typeof(Collider2D), typeof(Rigidbody2D), typeof(Health), typeof(Hurtbox), typeof(Pursuer), typeof(Sentry), typeof(Projectile) })
            {
                var before = original.GetComponentsInChildren(type, true);
                var after = variant.GetComponentsInChildren(type, true);
                Assert.AreEqual(before.Length, after.Length, type.Name);
                for (int i = 0; i < before.Length; i++)
                {
                    var changed = PrefabUtility.GetPropertyModifications(variant)
                        .Where(m => m.target == before[i] && m.propertyPath != "ProjectilePrefab").Select(m => m.propertyPath).ToArray();
                    CollectionAssert.IsEmpty(changed, $"{type.Name} {before[i].name}");
                }
            }
            if (name == "GoblinArcher")
                Assert.AreEqual(Variant("Arrow").GetComponent<Projectile>(), variant.GetComponent<Sentry>().ProjectilePrefab, "It shoots the matching arrow");
        }

        [Test]
        public void OnlyTheHeroineRoomUsesTheVariants()
        {
            string Guid(string path) => AssetDatabase.AssetPathToGUID(path);
            foreach (string goblin in new[] { "GoblinBlade", "GoblinArcher" })
            {
                string original = Guid($"{Source}{goblin}.prefab"), variant = Guid($"{Folder}{goblin}Illustrated.prefab");
                foreach (string scene in new[] { "ForestEncounter", "ForestAstra", "ForestHeroine" })
                {
                    string text = System.IO.File.ReadAllText($"Assets/_Project/Scenes/{scene}.unity");
                    bool heroine = scene == "ForestHeroine";
                    Assert.AreEqual(!heroine, text.Contains(original), $"{scene} and the original {goblin}");
                    Assert.AreEqual(heroine, text.Contains(variant), $"{scene} and the illustrated {goblin}");
                }
            }

            // The swap keeps every reference to the goblins, and drops the materials that ForestAstra gave them.
            var opened = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/ForestHeroine.unity");
            try
            {
                var roots = opened.GetRootGameObjects();
                var goblins = roots.SelectMany(r => r.GetComponentsInChildren<Health>(true)).Where(h => h.name.StartsWith("Goblin")).ToArray();
                CollectionAssert.AreEquivalent(new[] { "GoblinBlade", "GoblinArcher" }, goblins.Select(g => g.name));
                foreach (var goblin in goblins)
                {
                    foreach (var r in goblin.GetComponentInChildren<BlockoutPoser>(true).Model.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled))
                    {
                        if (r.GetComponent<BladeTrail>() == null)
                            Assert.AreEqual("AIGC/Heroine Illustrated", r.sharedMaterials[0].shader.name, $"{goblin.name}/{r.name}");
                    }
                }
                foreach (var ground in roots.SelectMany(r => r.GetComponentsInChildren<AstraGrounding>(true)))
                {
                    Assert.IsTrue(ground.Bodies.All(b => b != null), $"{ground.name} lost a body");
                    CollectionAssert.IsSubsetOf(goblins, ground.Bodies, $"{ground.name} darkens under both goblins");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(opened);
            }
        }
    }
}
