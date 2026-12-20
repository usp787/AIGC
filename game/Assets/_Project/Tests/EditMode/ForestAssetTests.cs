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

        private static Dictionary<string, Transform> Load(string model)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            Assert.IsNotNull(asset, $"{model}.fbx is missing. Run art/blender/{(model == "Hunter" ? "phase3b_knight" : "phase3a_blockout")}.py.");
            return RigMath.Index(asset.transform);
        }

        [Test]
        public void KnightCoatTailsClearTheThighsAtRest()
        {
            // HunterPoser swings each tail with the leg that would otherwise hit it, about the thigh pivot. That only
            // works if, at rest, no part of a tail lies inside a thigh: the front tail ahead of it, the back tail
            // behind it and both outside it at the sides.
            var rig = Load("Hunter");
            const float band = 0.02f;
            foreach (var side in new[] { "Thigh.L", "Thigh.R" })
            {
                Vector3 pivot = At(rig, side), knee = At(rig, side.Replace("Thigh", "Shin"));
                float Radial(Vector3 p) => new Vector2(p.x - pivot.x, p.z - pivot.z).magnitude;
                // Thigh radius around its axis, per height band.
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
        public void KnightHelmetCarriesTheCrestAndVisor()
        {
            var rig = Load("Hunter");
            var materials = new HashSet<string>(rig["Headwear"].GetComponent<Renderer>().sharedMaterials.Select(m => m.name));
            CollectionAssert.IsSubsetOf(new[] { "KnightSteel", "KnightVisor" }, materials);
            Assert.AreEqual("Headwear", rig["Crest"].parent.name);
            float crestTop = rig["Crest"].GetComponent<Renderer>().bounds.max.y;
            Assert.AreEqual(rig.Values.SelectMany(t => t.GetComponents<MeshRenderer>()).Max(r => r.bounds.max.y), crestTop, 1e-4f,
                "The crest is the highest point");
            Assert.That(rig["Headwear"].GetComponent<Renderer>().bounds.max.y, Is.InRange(1.68f, 1.78f), "Helmet crown");
        }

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

        [TestCase("Hunter", 1.7f, 1.95f)]
        [TestCase("GoblinBlade", 1.0f, 1.45f)]
        [TestCase("GoblinArcher", 1.1f, 1.5f)]
        public void CharacterFacesPlusXWithRightSideTowardCamera(string model, float minHeight, float maxHeight)
        {
            var rig = Load(model);
            string foot = model == "Hunter" ? "Boot" : "Foot";
            Assert.Greater(At(rig, "Head").y, At(rig, "Spine").y);
            Assert.Greater(At(rig, "Spine").y, At(rig, "Hips").y);
            Assert.Greater(At(rig, "Hips").y, At(rig, $"{foot}.R").y);
            Assert.Less(At(rig, "UpperArm.R").z, -0.05f, "The right arm should be on the camera side");
            Assert.Greater(At(rig, "UpperArm.L").z, 0.05f);
            Assert.Less(At(rig, $"Thigh.R").z, 0f);
            Assert.That(At(rig, $"{foot}.R").y, Is.InRange(0.03f, 0.2f), "Ankles sit just above the ground at Y = 0");

            float top = rig.Values.SelectMany(t => t.GetComponents<MeshRenderer>()).Max(r => r.bounds.max.y);
            Assert.That(top, Is.InRange(minHeight, maxHeight), "Overall height");

            // The posers apply bends on top of the rest rotation about local Z. Identity keeps that axis planar.
            foreach (var joint in new[] { "Hips", "Spine", "Neck", "Head", "UpperArm.R", "Forearm.R", "Hand.R", "Thigh.L", "Shin.L" })
                Assert.Less(Quaternion.Angle(rig[joint].localRotation, Quaternion.identity), 0.5f, $"{model} {joint} rest rotation");
        }

        [Test]
        public void WeaponsPointForwardFromTheirHands()
        {
            var hunter = Load("Hunter");
            Assert.Greater(At(hunter, "Saber.Tip").x - At(hunter, "Hand.R").x, 0.6f, "Saber along +X");
            var blade = Load("GoblinBlade");
            Assert.Greater(At(blade, "Cleaver.Tip").x - At(blade, "Hand.R").x, 0.2f);
            var archer = Load("GoblinArcher");
            Assert.AreEqual("Hand.L", archer["Bow"].parent.name);
            Assert.AreEqual("Hand.R", archer["NockedArrow"].parent.name);
            Assert.Greater(At(archer, "BowTip.Upper").y, At(archer, "BowTip.Lower").y + 0.8f);
            Assert.AreEqual("Bow", archer["String.Upper"].parent.name);
        }

        [TestCase("Arrow", "ArrowBody")]
        [TestCase("GoblinArcher", "NockedArrow")]
        public void ArrowsAreThickPaleBones(string model, string node)
        {
            // A thin wooden arrow was hard to see in the forest, especially in a window. The fired and the nocked
            // arrow share one bone mesh: about 0.16 units tall at the knuckle and 0.78 long, in a near-white material.
            var bone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/Bone.mat");
            Assert.IsNotNull(bone, "Bone.mat is missing. Run Tools > AIGC > Forest > Refresh Model Materials.");
            Assert.Greater(bone.GetColor("_BaseColor").grayscale, 0.8f);
            Assert.IsTrue(Load(model).TryGetValue(node, out var arrow), $"{model} has no {node}");
            var bounds = arrow.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(bounds.size.y, Is.InRange(0.14f, 0.2f), "Knuckle height");
            Assert.That(bounds.size.x, Is.InRange(0.72f, 0.85f), "Length");
            Assert.Greater(bounds.max.x, 0.7f, "The point leads along +X");
            CollectionAssert.Contains(arrow.GetComponent<Renderer>().sharedMaterials, bone);
        }

        [Test]
        public void ImportsUseForestMaterialsAndNoSceneObjects()
        {
            foreach (var model in new[] { "Hunter", "GoblinBlade", "GoblinArcher", "Arrow", "ForestProps" })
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

        [TestCase("Hunter")]
        [TestCase("GoblinBlade")]
        [TestCase("GoblinArcher")]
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
