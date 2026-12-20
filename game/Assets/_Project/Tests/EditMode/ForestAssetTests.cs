using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AIGC.Tests
{
    /// <summary>
    /// Checks the Blender blockout imports and the planar rig math. The posers rely on joints that face +X, keep
    /// their right side toward the camera (-Z), have identity rest rotations and use the Forest materials.
    /// </summary>
    public class ForestAssetTests
    {
        private const string Models = "Assets/_Project/Forest/Models/";
        private static readonly string[] Characters =
            { "KnightOpus", "DuelistOpus", "GoblinBladeOpus", "GoblinBladeNeon", "GoblinArcherOpus" };

        private static Dictionary<string, Transform> Load(string model)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            Assert.IsNotNull(asset, $"{model}.fbx is missing. Run art/blender/{Script(model)}.py.");
            return RigMath.Index(asset.transform);
        }

        private static string Script(string model) => model switch
        {
            "KnightOpus" => "phase3b_opus_knight",
            "DuelistOpus" => "phase3b_opus_duelist",
            "GoblinBladeNeon" => "phase3b_neon_goblins",
            "GoblinBladeOpus" or "GoblinArcherOpus" => "phase3b_opus_goblins",
            _ => "phase3a_blockout"
        };

        private static string FootJoint(string model) => model.StartsWith("Goblin") ? "Foot" : "Boot";

        [TestCase("KnightOpus", "CoatTail")]
        [TestCase("DuelistOpus", "CoatTail")]
        [TestCase("GoblinBladeOpus", "Loincloth")]
        [TestCase("GoblinBladeNeon", "Loincloth")]
        [TestCase("GoblinArcherOpus", "Loincloth")]
        public void SkirtFlapsClearTheThighsAtRest(string model, string flap)
        {
            // The posers swing each flap with the leg that would otherwise hit it, about the thigh pivot. That only
            // works if, at rest, no part of a flap lies inside a thigh: the front flap ahead of it, the back flap
            // behind it and both outside it at the sides.
            var rig = Load(model);
            const float band = 0.02f;
            foreach (var side in new[] { "Thigh.L", "Thigh.R" })
            {
                Vector3 pivot = At(rig, side), knee = At(rig, side.Replace("Thigh", "Shin"));
                float Radial(Vector3 p) => new Vector2(p.x - pivot.x, p.z - pivot.z).magnitude;
                // Thigh radius around its axis, per height band.
                var thigh = rig[side].GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => rig[side].TransformPoint(v)).ToArray();
                float ThighRadius(float y) => thigh.Where(p => Mathf.Abs(p.y - y) < band).Select(Radial).DefaultIfEmpty(0f).Max();
                foreach (var tail in new[] { $"{flap}.Front", $"{flap}.Back" })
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
        public void KnightHelmetCarriesTheCrestAndVisor()
        {
            var rig = Load("KnightOpus");
            var materials = new HashSet<string>(rig["Headwear"].GetComponent<Renderer>().sharedMaterials.Select(m => m.name));
            CollectionAssert.IsSubsetOf(new[] { "KnightSteel", "KnightVisor" }, materials);
            Assert.AreEqual("Headwear", rig["Crest"].parent.name);
            float crestTop = rig["Crest"].GetComponent<Renderer>().bounds.max.y;
            Assert.AreEqual(Top(rig), crestTop, 1e-4f, "The crest is the highest point");
            Assert.That(rig["Headwear"].GetComponent<Renderer>().bounds.max.y, Is.InRange(1.68f, 1.78f), "Helmet crown");
        }

        [Test]
        public void DuelistSharesTheKnightsLegsAndJointNames()
        {
            // HunterLook swaps the two models under one HunterPoser and one capsule, so every joint the poser binds
            // must exist in both, and the legs must match for the feet to stay planted on the same ground line.
            var knight = Load("KnightOpus");
            var duelist = Load("DuelistOpus");
            foreach (var joint in new[] { "Hips", "Spine", "Neck", "Head", "Headwear", "UpperArm.R", "Forearm.R", "Hand.R", "UpperArm.L",
                         "Forearm.L", "Hand.L", "Saber", "Saber.Tip", "CoatTail.Front", "CoatTail.Back" })
                Assert.IsTrue(duelist.ContainsKey(joint) && knight.ContainsKey(joint), joint);
            foreach (var joint in new[] { "Hips", "Thigh.R", "Shin.R", "Boot.R", "Thigh.L", "Shin.L", "Boot.L" })
                Assert.Less((At(duelist, joint) - At(knight, joint)).magnitude, 1e-3f, joint);
        }

        [Test]
        public void DuelistHatCarriesTheFeatherAndThePonytailHangsBehindTheHead()
        {
            var rig = Load("DuelistOpus");
            Assert.AreEqual("Headwear", rig["Feather"].parent.name);
            Assert.AreEqual("Head", rig["Ponytail"].parent.name);
            float featherTop = rig["Feather"].GetComponent<Renderer>().bounds.max.y;
            Assert.AreEqual(Top(rig), featherTop, 1e-4f, "The feather is the highest point");
            Assert.That(rig["Headwear"].GetComponent<Renderer>().bounds.max.y, Is.InRange(1.68f, 1.82f), "Hat crown");
            var tail = rig["Ponytail"].GetComponent<Renderer>().bounds;
            Assert.Less(tail.max.x, At(rig, "Head").x, "The ponytail hangs behind the head");
            Assert.Less(tail.min.y, At(rig, "Head").y, "The ponytail hangs below the head joint");
        }

        [TestCase("Hunter", "KnightOpus")]
        [TestCase("GoblinBlade", "GoblinBladeNeon")]
        [TestCase("GoblinArcher", "GoblinArcherOpus")]
        public void PrefabsPoseTheActiveCharacterModels(string prefab, string model)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Forest/Prefabs/{prefab}.prefab");
            Assert.IsNotNull(root, prefab);
            var poser = root.GetComponentInChildren<BlockoutPoser>(true);
            Assert.AreEqual(Models + model + ".fbx", SourcePath(poser.Model), $"{prefab} poser model");
            Assert.IsTrue(poser.Model.gameObject.activeSelf, $"{prefab} default model is active");
        }

        [Test]
        public void HunterPrefabOffersTheKnightAndTheDuelist()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Forest/Prefabs/Hunter.prefab");
            var looks = root.GetComponentInChildren<HunterLook>(true);
            Assert.IsNotNull(looks, "Run Tools > AIGC > Forest > Install Opus Character Models.");
            CollectionAssert.AreEqual(new[] { "Knight (Opus)", "Duelist (Opus)" }, looks.Looks.Select(l => l.Name));
            CollectionAssert.AreEqual(new[] { Models + "KnightOpus.fbx", Models + "DuelistOpus.fbx" }, looks.Looks.Select(l => SourcePath(l.Model)));
            Assert.AreSame(root.GetComponentInChildren<HunterPoser>(true), looks.Poser);
            Assert.IsFalse(looks.Looks[1].Model.gameObject.activeSelf, "Only the default look is active in the prefab");
            foreach (var look in looks.Looks)
                Assert.IsTrue(look.Trail != null && look.Trail.transform.IsChildOf(look.Model), $"{look.Name} has its own blade trail");
        }

        private static string SourcePath(Transform instance) =>
            AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject));

        private static float Top(Dictionary<string, Transform> rig) =>
            rig.Values.SelectMany(t => t.GetComponents<MeshRenderer>()).Max(r => r.bounds.max.y);

        private static Vector3 At(Dictionary<string, Transform> rig, string joint)
        {
            Assert.IsTrue(rig.TryGetValue(joint, out var t), $"Missing joint {joint}");
            return t.position;
        }

        [Test]
        public void PlayerStartsInTheForestAndKeepsBothTestRooms()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)).ToList();
            Assert.AreEqual("ForestEncounter", scenes.FirstOrDefault(), "Startup scene");
            CollectionAssert.IsSubsetOf(new[] { "CombatRoom", "FirstRoom" }, scenes);
            CollectionAssert.Contains(scenes, FramePacingProbe.BenchmarkScene, "The benchmark loads CombatRoom by name");
        }

        [TestCase("KnightOpus", 1.7f, 1.95f)]
        [TestCase("DuelistOpus", 1.7f, 1.95f)]
        [TestCase("GoblinBladeOpus", 1.0f, 1.45f)]
        [TestCase("GoblinBladeNeon", 1.0f, 1.45f)]
        [TestCase("GoblinArcherOpus", 1.1f, 1.5f)]
        public void CharacterFacesPlusXWithRightSideTowardCamera(string model, float minHeight, float maxHeight)
        {
            var rig = Load(model);
            string foot = FootJoint(model);
            Assert.Greater(At(rig, "Head").y, At(rig, "Spine").y);
            Assert.Greater(At(rig, "Spine").y, At(rig, "Hips").y);
            Assert.Greater(At(rig, "Hips").y, At(rig, $"{foot}.R").y);
            Assert.Less(At(rig, "UpperArm.R").z, -0.05f, "The right arm should be on the camera side");
            Assert.Greater(At(rig, "UpperArm.L").z, 0.05f);
            Assert.Less(At(rig, $"Thigh.R").z, 0f);
            Assert.That(At(rig, $"{foot}.R").y, Is.InRange(0.03f, 0.2f), "Ankles sit just above the ground at Y = 0");

            Assert.That(Top(rig), Is.InRange(minHeight, maxHeight), "Overall height");

            // The posers apply bends on top of the rest rotation about local Z. Identity keeps that axis planar.
            foreach (var joint in new[] { "Hips", "Spine", "Neck", "Head", "UpperArm.R", "Forearm.R", "Hand.R", "Thigh.L", "Shin.L" })
                Assert.Less(Quaternion.Angle(rig[joint].localRotation, Quaternion.identity), 0.5f, $"{model} {joint} rest rotation");
        }

        [Test]
        public void WeaponsPointForwardFromTheirHands()
        {
            foreach (var model in new[] { "KnightOpus", "DuelistOpus" })
            {
                var hunter = Load(model);
                Assert.Greater(At(hunter, "Saber.Tip").x - At(hunter, "Hand.R").x, 0.6f, $"{model} saber along +X");
            }
            foreach (var model in new[] { "GoblinBladeOpus", "GoblinBladeNeon" })
            {
                var blade = Load(model);
                Assert.Greater(At(blade, "Cleaver.Tip").x - At(blade, "Hand.R").x, 0.2f, $"{model} cleaver along +X");
            }
            var neonBlade = Load("GoblinBladeNeon");
            var cleaverMesh = neonBlade["Cleaver"].GetComponent<MeshFilter>().sharedMesh;
            var cleaverMats = neonBlade["Cleaver"].GetComponent<Renderer>().sharedMaterials;
            var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/Iron.mat");
            var ironEdge = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/IronEdge.mat");
            CollectionAssert.Contains(cleaverMats, iron);
            CollectionAssert.Contains(cleaverMats, ironEdge);
            Assert.That(cleaverMesh.bounds.size.y, Is.InRange(0.20f, 0.28f), "Broad cleaver silhouette");
            var edgeBounds = cleaverMesh.GetSubMesh(System.Array.IndexOf(cleaverMats, ironEdge)).bounds;
            Assert.AreEqual(cleaverMesh.bounds.min.y, edgeBounds.min.y, 1e-3f, "Bright edge leads along -Y");
            Assert.Greater(edgeBounds.size.y, 0.05f, "Readable honed edge strip");
            Assert.Greater(ironEdge.GetColor("_BaseColor").grayscale - iron.GetColor("_BaseColor").grayscale, 0.4f,
                "Edge reads clearly brighter than forged iron body");
            var archer = Load("GoblinArcherOpus");
            Assert.AreEqual("Hand.L", archer["Bow"].parent.name);
            Assert.AreEqual("Hand.R", archer["NockedArrow"].parent.name);
            Assert.Greater(At(archer, "BowTip.Upper").y, At(archer, "BowTip.Lower").y + 0.8f);
            Assert.AreEqual("Bow", archer["String.Upper"].parent.name);
        }

        [TestCase("Arrow", "ArrowBody")]
        [TestCase("GoblinArcherOpus", "NockedArrow")]
        public void ArrowsArePaleBonesWithFlatStoneHeads(string model, string node)
        {
            // A thin wooden arrow was hard to see in the forest, especially in a window, and a bone with a round
            // point read as a rocket. The fired and the nocked arrow share one mesh: a near-white bone shaft about
            // 0.8 long with a flat, barbed stone head in the gameplay plane at the front.
            var bone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/Bone.mat");
            var flint = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/Flint.mat");
            Assert.IsTrue(bone != null && flint != null, "Run Tools > AIGC > Forest > Refresh Model Materials.");
            Assert.Greater(bone.GetColor("_BaseColor").grayscale, 0.8f);
            Assert.IsTrue(Load(model).TryGetValue(node, out var arrow), $"{model} has no {node}");
            var mesh = arrow.GetComponent<MeshFilter>().sharedMesh;
            var bounds = mesh.bounds;
            Assert.That(bounds.size.y, Is.InRange(0.14f, 0.2f), "Height across the barbs");
            Assert.That(bounds.size.x, Is.InRange(0.72f, 0.85f), "Length");
            Assert.Greater(bounds.max.x, 0.7f, "The point leads along +X");
            var materials = arrow.GetComponent<Renderer>().sharedMaterials;
            CollectionAssert.Contains(materials, bone);
            var head = mesh.GetSubMesh(System.Array.IndexOf(materials, flint)).bounds;
            Assert.AreEqual(bounds.max.x, head.max.x, 1e-3f, "The stone is the point");
            Assert.Greater(head.min.x, bounds.min.x + 0.45f, "The stone sits at the front");
            Assert.That(head.size.y, Is.InRange(0.13f, 0.18f), "The barbs span wider than the shaft");
            Assert.Less(head.size.z, 0.04f, "The head is a flat flake, not a cone");
        }

        [Test]
        public void ImportsUseForestMaterialsAndNoSceneObjects()
        {
            foreach (var model in Characters.Concat(new[] { "Arrow", "ForestProps" }))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(Models + model + ".fbx");
                Assert.IsTrue(importer.bakeAxisConversion, model);
                Assert.IsFalse(importer.importCameras || importer.importLights || importer.importAnimation, model);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
                Assert.IsEmpty(asset.GetComponentsInChildren<Collider>(true), model);
                foreach (var renderer in asset.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                        StringAssert.StartsWith("Assets/_Project/Forest/Materials/", AssetDatabase.GetAssetPath(material),
                            $"{model}/{renderer.name}");
                }
            }
            var props = Load("ForestProps");
            foreach (var prop in new[] { "PineA", "PineB", "PineSmall", "TrunkNear", "RockA", "StoneBlockA", "MossSlab", "GrassTuft",
                         "Bush", "Root", "Pitcher", "Rope", "LanternPost" })
                Assert.IsTrue(props.ContainsKey(prop), prop);
        }

        [TestCase("KnightOpus")]
        [TestCase("DuelistOpus")]
        [TestCase("GoblinBladeOpus")]
        [TestCase("GoblinBladeNeon")]
        [TestCase("GoblinArcherOpus")]
        [TestCase("Arrow")]
        [TestCase("ForestProps")]
        public void EveryNodeKeepsTheModelAxes(string model)
        {
            // Axis conversion must be baked into the meshes. A converted root rotation would tilt the joint bend
            // axis and lay down prop meshes that the scene uses without their node.
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx").transform;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var relative = Quaternion.Inverse(root.rotation) * t.rotation;
                Assert.Less(Quaternion.Angle(relative, Quaternion.identity), 0.5f, $"{model}/{t.name} rotation {relative.eulerAngles}");
                Assert.Less((t.lossyScale - Vector3.one).magnitude, 0.001f, $"{model}/{t.name} scale {t.lossyScale}");
            }
        }

        // Trunks continue below the ground so slopes and perspective never show their ends.
        [TestCase("PineA", -0.5f, 14f, 16f)]
        [TestCase("PineSmall", -0.5f, 4.5f, 5.5f)]
        [TestCase("TrunkNear", -4.5f, 17f, 19f)]
        [TestCase("GrassTuft", -0.05f, 0.1f, 0.3f)]
        [TestCase("Bush", -0.1f, 0.4f, 0.8f)]
        [TestCase("LanternPost", -0.05f, 2.2f, 2.4f)]
        public void PropMeshesStandOnTheirPivot(string prop, float lowest, float minHeight, float maxHeight)
        {
            var props = Load("ForestProps");
            var bounds = props[prop].GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(bounds.min.y, Is.InRange(lowest, 0.05f), $"{prop} base {bounds}");
            Assert.That(bounds.max.y, Is.InRange(minHeight, maxHeight), $"{prop} height {bounds}");
        }

        [Test]
        public void TwoBoneReachesTargetsAndBendsTheRequestedWay()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 200; i++)
            {
                float upper = 0.3f + (float)random.NextDouble() * 0.2f, lower = 0.3f + (float)random.NextDouble() * 0.2f;
                float angle = (float)random.NextDouble() * 360f;
                float distance = Mathf.Abs(upper - lower) + 0.01f + (float)random.NextDouble() * (upper + lower - Mathf.Abs(upper - lower) - 0.02f);
                var root = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                var target = root + RigMath.Limb(angle) * distance;
                bool forward = i % 2 == 0;
                var (a, b) = RigMath.TwoBone(root, target, upper, lower, forward);
                var middle = root + RigMath.Limb(a) * upper;
                var end = middle + RigMath.Limb(b) * lower;
                Assert.Less((end - target).magnitude, 1e-3f, $"case {i}");
                // A forward bend puts the middle joint on the +X side of the root-target line, seen with the limb pointing down.
                float side = Vector3.Cross(target - root, middle - root).z;
                Assert.That(forward ? side > -1e-5f : side < 1e-5f, $"case {i} bend side");
            }

            // Out of reach: the limb straightens toward the target.
            var (u, l) = RigMath.TwoBone(Vector2.zero, new Vector2(0f, -5f), 0.4f, 0.4f, true);
            Assert.AreEqual(0f, u, 1f);
            Assert.AreEqual(0f, l, 1f);
        }

        [Test]
        public void SpringSettlesWithoutOvershootAtAnyFrameRate()
        {
            foreach (float dt in new[] { 1f / 30f, 1f / 60f, 1f / 144f })
            {
                float value = 0f, velocity = 0f, peak = 0f;
                for (float t = 0f; t < 2f; t += dt)
                    peak = Mathf.Max(peak, RigMath.Spring(ref value, ref velocity, 1f, 4f, dt));
                Assert.AreEqual(1f, value, 0.01f);
                Assert.LessOrEqual(peak, 1.02f);
            }
        }
    }
}
