using System;
using System.Collections.Generic;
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
    /// Phase 3E stage passes in ForestHeroine: the clump atlas and its cutout material, lip tufts that cover both lips
    /// without covering the feet line or piercing the cliff face, the lighting wiring and its shadow atlas budget, the
    /// traced pipeline warmup, and isolation from the other forest scenes.
    /// </summary>
    public class StageAssetTests
    {
        const string Root = "Assets/_Project/Forest/Stage/";
        const string Generated = Root + "Generated/";
        const string Scene = "Assets/_Project/Scenes/ForestHeroine.unity";
        const float Lip = 26.5f, LedgeTop = 1.9f;

        static Mesh MeshFor(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(Generated + name + ".asset");

        [Test]
        public void AtlasKeepsItsCoverageAndTheTuftMaterialClipsAtTheSameValue()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "EdgeTufts.png");
            Assert.IsNotNull(importer, "Run tools/pipeline/build_edge_tufts.py");
            Assert.IsTrue(importer.mipmapEnabled);
            Assert.IsTrue(importer.mipMapsPreserveCoverage, "Without it the clumps thin out at game distance");
            // AIGC/Astra Surface clips foliage at 0.42.
            Assert.AreEqual(0.42f, importer.alphaTestReferenceValue, 1e-4f);
            Assert.IsTrue(importer.alphaIsTransparency, "Transparent texels keep the colour of their neighbours");
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);

            var tufts = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Tufts.mat");
            Assert.AreEqual("AIGC/Astra Surface", tufts.shader.name);
            Assert.IsTrue(tufts.IsKeywordEnabled("_CUTOUT"));
            Assert.AreEqual(0f, tufts.GetFloat("_Cull"), "Rolled cards show both faces");
            Assert.AreEqual(Root + "EdgeTufts.png", AssetDatabase.GetAssetPath(tufts.GetTexture("_BaseMap")));
            foreach (var pass in new[] { "ForwardLit", "DepthOnly", "DepthNormals", "ShadowCaster" })
                Assert.GreaterOrEqual(tufts.FindPass(pass), 0, "Tufts need " + pass);
            foreach (var name in new[] { "AIGC/Astra Surface", "AIGC/Stage Beam", "AIGC/Stage Glow" })
            {
                var shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name);
            }
        }

        [Test]
        public void LipTuftsCoverBothLipsWithoutCoveringTheFeetLine()
        {
            var road = MeshFor("Trail lip tufts");
            var ledge = MeshFor("Ridge lip tufts");
            var rear = MeshFor("Rear tufts");
            Assert.IsTrue(road && ledge && rear, "Run ForestStage.InstallEdgeGrass");

            Assert.IsTrue(road.vertices.All(v => v.x <= Lip), "Road tufts must not pierce the front of the cliff");
            Assert.IsTrue(ledge.vertices.All(v => v.x >= Lip), "Ledge tufts stay on the ledge");
            Assert.LessOrEqual(road.bounds.max.y, 0.40f + 1e-4f);
            Assert.LessOrEqual(ledge.bounds.max.y, LedgeTop + 0.19f + 1e-4f);
            Assert.Greater(rear.bounds.min.z, 2f, "Rear tufts stand behind the action plane");

            // The projection of ForestEncounterTests.ForegroundNeverCoversTheFeetLineInTheFightingSpan, from the lowest
            // camera. A whole mesh must stay under the line, since one mesh spans the fighting span.
            const float cameraY = 0.82f + 2.9f, cameraZ = -20f;
            foreach (var (mesh, surface) in new[] { (road, 0f), (ledge, LedgeTop) })
            {
                var b = mesh.bounds;
                Assert.LessOrEqual(b.max.z, -0.6f, $"{mesh.name} stands in front of the action plane");
                float k = -cameraZ / (b.min.z - cameraZ);
                float projectedTop = cameraY + (b.max.y - cameraY) * k;
                Assert.Less(projectedTop, surface + 0.08f, $"{mesh.name} covers the feet line");
            }

            // No gaps: every 10 cm of each lip has a clump, and most of it has two.
            AssertCovered(road, -3f, Lip - 0.25f, 1.6f);
            AssertCovered(ledge, Lip + 0.25f, 45.6f, 1.6f);
            AssertCovered(rear, -3f, Lip - 0.1f, 1f);
            AssertCovered(rear, Lip + 0.4f, 45.6f, 1f);
        }

        // Each clump is one quad of four vertices.
        static void AssertCovered(Mesh mesh, float start, float end, float meanLayers)
        {
            var v = mesh.vertices;
            Assert.AreEqual(0, v.Length % 4);
            var spans = new List<Vector2>();
            for (int i = 0; i < v.Length; i += 4)
            {
                float min = Mathf.Min(v[i].x, v[i + 1].x, v[i + 2].x, v[i + 3].x);
                float max = Mathf.Max(v[i].x, v[i + 1].x, v[i + 2].x, v[i + 3].x);
                spans.Add(new Vector2(min, max));
            }
            int samples = 0, layers = 0;
            for (float x = start; x <= end; x += 0.1f)
            {
                int count = spans.Count(s => s.x <= x && x <= s.y);
                Assert.Greater(count, 0, $"{mesh.name} leaves a gap at x {x:0.0}");
                samples++;
                layers += count;
            }
            Assert.GreaterOrEqual(layers / (float)samples, meanLayers, $"{mesh.name} is too sparse");
        }

        [Test]
        public void LightingPassIsWiredAndItsShadowsFitTheAtlas()
        {
            WithScene(scene =>
            {
                var stages = All<StageLighting>(scene);
                Assert.AreEqual(1, stages.Length);
                var stage = stages[0];
                Assert.AreEqual("ForestEncounter/Scenery/Stage lighting", PathOf(stage.transform));
                CollectionAssert.AreEquivalent(new[] { "Moon shafts", "Campfire", "Strike light", "Stage volume" },
                    stage.Added.Select(a => a.name));
                Assert.IsTrue(stage.Added.All(a => a.activeSelf), "The scene shows the pass in the editor");

                Assert.AreEqual(5, stage.Shadowed.Length);
                foreach (var pool in stage.Shadowed)
                {
                    Assert.AreEqual("Canopy opening", pool.name);
                    Assert.AreEqual(LightType.Spot, pool.type);
                    Assert.AreEqual(LightShadows.None, pool.shadows, "The pass shadows the pools only while it is on");
                }
                Assert.AreEqual(1, stage.ShadowTier, "Medium tier");
                var directional = All<Light>(scene).Where(l => l.type == LightType.Directional).ToArray();
                CollectionAssert.AreEquivalent(directional, stage.Dimmed);
                Assert.Greater(stage.ShadowedGain, 1f);
                Assert.That(stage.DimmedGain, Is.InRange(0.7f, 1f), "The night dims, but the fighters stay readable");

                var fire = stage.GetComponentsInChildren<Light>(true).Single(l => l.name == "Fire light");
                var strike = stage.GetComponentsInChildren<StrikeLight>(true).Single();
                Assert.AreEqual(LightShadows.Soft, fire.shadows);
                Assert.IsNotNull(fire.GetComponent<FireFlicker>());
                Assert.IsNotNull(strike.Player, "The strike light follows the room's player");
                Assert.IsFalse(strike.enabled, "Off on trial: its patch on the road looked like a reflection of the weapon");
                Assert.AreEqual(0f, strike.GetComponent<Light>().intensity, "The lamp itself is dark without the component");
                Assert.AreEqual(0, Tier(fire), "Low tier");
                Assert.AreEqual(0, Tier(strike.GetComponent<Light>()), "Low tier");

                // Every shadowed light of the pass at once: five spots and two points of six faces each.
                for (int i = 0; i < QualitySettings.count; i++)
                {
                    if (QualitySettings.GetRenderPipelineAssetAt(i) is not UniversalRenderPipelineAsset urp ||
                        !urp.supportsAdditionalLightShadows)
                        continue;
                    long medium = urp.additionalLightsShadowResolutionTierMedium, low = urp.additionalLightsShadowResolutionTierLow;
                    long need = stage.Shadowed.Length * medium * medium + 2 * 6 * low * low;
                    long atlas = (long)urp.additionalLightsShadowmapResolution * urp.additionalLightsShadowmapResolution;
                    Assert.LessOrEqual(need, atlas, $"{QualitySettings.names[i]}: the shadowed lights overflow the atlas");
                }

                Assert.IsEmpty(stage.GetComponentsInChildren<Collider2D>(true), "Lighting is presentation only");
                Assert.IsEmpty(stage.GetComponentsInChildren<Collider>(true), "Lighting is presentation only");
                var grass = stage.transform.parent.Find("Stage edge grass");
                Assert.IsNotNull(grass, "Run ForestStage.InstallEdgeGrass");
                Assert.IsEmpty(grass.GetComponentsInChildren<Collider2D>(true), "Grass is presentation only");
                Assert.IsTrue(grass.GetComponentsInChildren<MeshRenderer>().All(r => r.shadowCastingMode == ShadowCastingMode.Off),
                    "Tufts cast no shadows onto the road");
            });
        }

        [Test]
        public void StageVolumeSoftensOnlyThePaintedDistance()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "StageVolume.asset");
            Assert.IsNotNull(profile);
            Assert.IsTrue(profile.TryGet(out DepthOfField depth) && depth.active);
            Assert.AreEqual(DepthOfFieldMode.Gaussian, depth.mode.value);
            // The camera stands 20 m in front of the action plane and the rear rocks about 3 m behind it.
            Assert.Greater(depth.gaussianStart.value, 26f, "The playable depth stays sharp");
            Assert.IsTrue(profile.TryGet(out Bloom bloom) && bloom.intensity.value > 0f);
            Assert.IsTrue(profile.TryGet(out SplitToning toning) && toning.active);
            WithScene(scene =>
            {
                var volumes = All<Volume>(scene);
                var stage = volumes.Single(v => v.sharedProfile == profile);
                Assert.IsTrue(stage.isGlobal);
                Assert.IsTrue(volumes.Where(v => v != stage).All(v => v.priority < stage.priority),
                    "The stage volume overrides the forest volume while it is on");
            });
        }

        [Test]
        public void ForestHeroineWarmsATracedDirect3D12CollectionOnLoad()
        {
            WithScene(scene =>
            {
                var warmups = All<PipelineWarmup>(scene);
                Assert.AreEqual(1, warmups.Length);
                Assert.AreEqual("ForestEncounter/Scenery/Stage lighting", PathOf(warmups[0].transform),
                    "On the group root, so it runs with the pass on or off");
                Assert.IsNotNull(warmups[0].GetComponent<StageLighting>(), "Beside the pass switch, not in a toggled child");
                var collections = warmups[0].Collections;
                Assert.IsNotEmpty(collections, "Trace a run as game/README.md describes, then run ForestStage.InstallLighting");
                CollectionAssert.AllItemsAreNotNull(collections);
                CollectionAssert.AreEquivalent(ForestStageCollections(), collections, "The scene lists every traced collection");
                // The player defaults to Direct3D 12 on Windows, where a missing state stalls the frame that first needs it.
                var d3d12 = collections.Where(c => c.graphicsDeviceType == GraphicsDeviceType.Direct3D12 &&
                                                   c.runtimePlatform == RuntimePlatform.WindowsPlayer).ToArray();
                Assert.AreEqual(1, d3d12.Length, "One Windows Direct3D 12 collection");
                Assert.Greater(d3d12[0].variantCount, 0);
                Assert.Greater(d3d12[0].totalGraphicsStateCount, 0);
                Assert.AreEqual("PC", d3d12[0].qualityLevelName, "Traced at the quality level the player runs");
            });
        }

        static GraphicsStateCollection[] ForestStageCollections() =>
            AssetDatabase.FindAssets("", new[] { Root + "Warmup" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".graphicsstate", StringComparison.Ordinal))
                .Select(AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>)
                .ToArray();

        [Test]
        public void StagePassesStayInForestHeroine()
        {
            var heroine = AssetDatabase.GetDependencies(Scene);
            foreach (var path in new[] { "EdgeTufts.png", "StageVolume.asset", "Generated/Tufts.mat", "Generated/Moon shaft.mat",
                         "Warmup/ForestHeroine-D3D12.graphicsstate" })
                CollectionAssert.Contains(heroine, Root + path);
            foreach (var other in new[] { "ForestAstra", "ForestEncounter", "CombatRoom", "FirstRoom" })
            {
                Assert.IsFalse(AssetDatabase.GetDependencies($"Assets/_Project/Scenes/{other}.unity").Any(a => a.StartsWith(Root)),
                    $"{other} works without the stage passes");
            }
        }

        [Test]
        public void CommandLineTurnsThePassOffOnlyWhenAsked()
        {
            Assert.IsTrue(StageLighting.OffOnCommandLine(new[] { "AIGC.exe", "-stage-lighting", "off" }));
            Assert.IsTrue(StageLighting.OffOnCommandLine(new[] { "AIGC.exe", "-benchmark-forest", "-stage-lighting", "OFF" }));
            Assert.IsFalse(StageLighting.OffOnCommandLine(new[] { "AIGC.exe", "-stage-lighting", "on" }));
            Assert.IsFalse(StageLighting.OffOnCommandLine(new[] { "AIGC.exe", "-stage-lighting" }));
            Assert.IsFalse(StageLighting.OffOnCommandLine(new[] { "AIGC.exe", "off" }));
            Assert.IsFalse(StageLighting.OffOnCommandLine(Array.Empty<string>()));
        }

        static int Tier(Light light)
        {
            var data = light.GetComponent<UniversalAdditionalLightData>();
            Assert.IsNotNull(data, light.name);
            return new SerializedObject(data).FindProperty("m_AdditionalLightsShadowResolutionTier").intValue;
        }

        static T[] All<T>(UnityEngine.SceneManagement.Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // Opens the scene beside whatever is open and closes it again, unless it was already open.
        static void WithScene(Action<UnityEngine.SceneManagement.Scene> check)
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
