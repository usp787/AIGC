using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AIGC.Tests
{
    /// <summary>
    /// The stage lighting pass of VillageStreet as saved: its wiring, the order and maps of the paintings that take light,
    /// the shadow atlas budget, the skyline that shades the heroine, and that the pass stays out of the other rooms.
    /// </summary>
    public class VillageStageAssetTests
    {
        const string Root = "Assets/_Project/Village/Stage/";
        const string Scene = "Assets/_Project/Scenes/VillageStreet.unity";
        static readonly string[] BackToFront = { "Sky", "Hills", "Fields", "Street front", "Forge smoke", "Forge picture", "Tavern door leaf" };

        [Test]
        public void ReliefMapsHoldSlopesAndCompress()
        {
            foreach (var (name, width, height, wrap) in new[] { ("StreetRelief", 8192, 1024, TextureWrapMode.Clamp),
                ("ForgeRelief", 1024, 1024, TextureWrapMode.Clamp), ("CobblesRelief", 1024, 1024, TextureWrapMode.Repeat) })
            {
                string path = $"{Root}{name}.png";
                var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.IsNotNull(map, $"{name} is missing. Run tools/pipeline/build_village_relief.py");
                Assert.AreEqual(new Vector2Int(width, height), new Vector2Int(map.width, map.height), name);
                Assert.AreEqual(wrap, map.wrapMode, name);
                Assert.IsFalse(((TextureImporter)AssetImporter.GetAtPath(path)).sRGBTexture, $"{name} holds slopes, not colours");
                Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(map.graphicsFormat), name);
            }
        }

        [Test]
        public void PassIsWiredAndLeavesTheLampsToTheirDrivers()
        {
            WithScene(scene =>
            {
                var stage = All<StageLighting>(scene).Single();
                Assert.AreEqual("Stage lighting", stage.name);
                Assert.IsTrue(stage.Added.All(a => a != null && a.activeSelf), "The scene shows the pass in the editor");
                Assert.IsEmpty(stage.GetComponentsInChildren<Collider2D>(true), "Lighting is presentation only");
                Assert.IsEmpty(stage.GetComponentsInChildren<Collider>(true), "Lighting is presentation only");

                // The doors and the flicker set the brightness of these lamps in every frame or swing.
                Assert.AreEqual(1f, stage.ShadowedGain);
                Assert.AreEqual(7, stage.Shadowed.Distinct().Count(l => l != null));
                foreach (var door in All<SwingDoor>(scene))
                    CollectionAssert.Contains(stage.Shadowed, door.Spill);

                // One sun at a time.
                var old = scene.GetRootGameObjects().Select(g => g.GetComponent<Light>()).Single(l => l && l.type == LightType.Directional);
                CollectionAssert.AreEqual(new[] { old }, stage.Dimmed);
                Assert.AreEqual(0f, stage.DimmedGain);
                var sun = stage.GetComponentsInChildren<Light>(true).Single(l => l.type == LightType.Directional);
                Assert.AreEqual(LightShadows.Soft, sun.shadows);
                Assert.Less(sun.transform.forward.z, 0f, "It stands behind the houses");
            });
        }

        [Test]
        public void PaintingsKeepTheirOrderAndWriteDepth()
        {
            WithScene(scene =>
            {
                var stage = All<StageLighting>(scene).Single();
                Assert.IsTrue(stage.Repainted.All(r => r.Renderer != null && r.Material != null));
                Assert.AreEqual(stage.Repainted.Length, stage.Repainted.Select(r => r.Renderer).Distinct().Count());
                var queues = BackToFront.Select(n => stage.Repainted.Single(r => r.Renderer.name == n).Material.renderQueue).ToArray();
                CollectionAssert.IsOrdered(queues);
                CollectionAssert.AllItemsAreUnique(queues);
                Assert.LessOrEqual(queues.Max(), (int)RenderQueue.GeometryLast, "Later queues are missing from the depth texture, and the depth of field blurs them");

                // The pass shows the same paintings as the original.
                foreach (var repaint in stage.Repainted)
                {
                    var before = repaint.Renderer.sharedMaterial;
                    Assert.AreEqual(before.GetTexture("_BaseMap"), repaint.Material.GetTexture("_BaseMap"), repaint.Renderer.name);
                    Assert.AreNotEqual(before, repaint.Material, "The scene is saved with the original materials");
                }

                var shadows = stage.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.shadowCastingMode != ShadowCastingMode.Off).ToArray();
                Assert.AreEqual(2, shadows.Length, "Only the outlines of the street and the forge cast shadows");
                foreach (var shadow in shadows)
                {
                    // Large triangles bend under the near plane of a shadow cascade and let light through at the kerb.
                    var mesh = shadow.GetComponent<MeshFilter>().sharedMesh;
                    Assert.Greater(mesh.vertexCount, mesh.bounds.size.x * mesh.bounds.size.y * 0.9f, shadow.name);
                }
                Assert.IsTrue(shadows.All(r => r.shadowCastingMode == ShadowCastingMode.ShadowsOnly));
            });
        }

        [Test]
        public void ShadowedLampsFitTheAtlas()
        {
            WithScene(scene =>
            {
                var stage = All<StageLighting>(scene).Single();
                var spots = stage.GetComponentsInChildren<Light>(true).Where(l => l.type == LightType.Spot && l.shadows != LightShadows.None).ToArray();
                Assert.IsNotEmpty(spots);
                foreach (var spot in spots)
                    Assert.AreEqual(1, new SerializedObject(spot.GetComponent<UniversalAdditionalLightData>())
                        .FindProperty("m_AdditionalLightsShadowResolutionTier").intValue, spot.name);
                Assert.AreEqual(0, stage.ShadowTier);
                for (int i = 0; i < QualitySettings.count; i++)
                {
                    if (QualitySettings.GetRenderPipelineAssetAt(i) is not UniversalRenderPipelineAsset urp || !urp.supportsAdditionalLightShadows)
                        continue;
                    long low = urp.additionalLightsShadowResolutionTierLow, medium = urp.additionalLightsShadowResolutionTierMedium;
                    long atlas = (long)urp.additionalLightsShadowmapResolution * urp.additionalLightsShadowmapResolution;
                    Assert.LessOrEqual(stage.Shadowed.Length * 6 * low * low + spots.Length * medium * medium, atlas, QualitySettings.names[i]);
                }
            });
        }

        [Test]
        public void HeroineIsInTheShadeOfTheHousesAndInTheSunBetweenThem()
        {
            WithScene(scene =>
            {
                var tone = All<SunlitTone>(scene).Single();
                Assert.AreEqual(All<CombatRoom>(scene).Single().Player.transform, tone.Subject);
                Assert.Greater(tone.Skyline.Max(), 9f, "The spire");
                Assert.Greater(tone.Skyline.Min(), 0f);
                foreach (float x in new[] { 6f, 13f, 65f, 75f })
                    Assert.Less(tone.ExposureAt(new Vector3(x, 0.82f, 0f)), 0.1f, $"Shade at {x}");
                foreach (float x in new[] { 26f, 31f, 38f, 53f })
                    Assert.Greater(tone.ExposureAt(new Vector3(x, 0.82f, 0f)), 0.8f, $"Sun at {x}");
            });
        }

        [Test]
        public void VolumeBlursOnlyWhatLiesBehindTheFields()
        {
            WithScene(scene =>
            {
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "StageVolume.asset");
                Assert.IsTrue(profile.TryGet(out DepthOfField depth) && depth.active);
                Assert.AreEqual(DepthOfFieldMode.Gaussian, depth.mode.value);
                float eye = All<Camera>(scene).Single().transform.position.z;
                float fields = All<MeshRenderer>(scene).Single(r => r.name == "Fields").bounds.max.z - eye;
                Assert.Greater(depth.gaussianStart.value, fields, "Street, houses and fields stay sharp");
                var volumes = All<Volume>(scene);
                var stage = volumes.Single(v => v.sharedProfile == profile);
                Assert.IsTrue(volumes.Where(v => v != stage).All(v => v.priority < stage.priority));
            });
        }

        [Test]
        public void PassStaysInTheVillage()
        {
            foreach (string other in new[] { "ForestHeroine", "ForestAstra", "ForestEncounter", "CombatRoom", "FirstRoom" })
                Assert.IsFalse(AssetDatabase.GetDependencies($"Assets/_Project/Scenes/{other}.unity").Any(a => a.StartsWith(Root)), other);
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        // Opens the scene beside whatever is open and closes it again, unless it was already open.
        static void WithScene(Action<Scene> check)
        {
            var existing = SceneManager.GetSceneByPath(Scene);
            bool opened = !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(Scene, OpenSceneMode.Additive) : existing;
            try
            {
                check(scene);
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
