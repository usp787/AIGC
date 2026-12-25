using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// Explicit captures of the village street for visual review. Writes PNGs to game/Recordings/Phase4A-Village/.
    /// Run via -testFilter AIGC.Tests.VillageCaptureTests. The HUD and the fade are screen overlays and not in them,
    /// except in the shots of the prompt.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    [Explicit("Writes village captures"), Category("Capture")]
    public class VillageCaptureTests
    {
        private readonly VillageRig rig = new();
        private string folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase4A-Village"));
            Directory.CreateDirectory(folder);
            yield return rig.Load();
        }

        [TearDown]
        public void TearDown() => rig.Unload();

        private Texture2D Grab(int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            var cam = rig.Camera;
            cam.targetTexture = target;
            var request = new RenderPipeline.StandardRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(cam, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            frame.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            Object.Destroy(target);
            return frame;
        }

        private void Save(string name, int width = 1920, int height = 1080, bool overlays = false)
        {
            // Overlays skip a camera's own picture, so they are drawn by the camera for one shot.
            var canvases = overlays ? Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude) : new Canvas[0];
            foreach (var canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = rig.Camera;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();
            var frame = Grab(width, height);
            foreach (var canvas in canvases)
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            Object.Destroy(frame);
        }

        /// <summary>Sets the aspect before the camera settles, so its limits fit the picture.</summary>
        private IEnumerator Shot(string name, float x, int facing, int width = 1920, int height = 1080)
        {
            rig.Camera.aspect = (float)width / height;
            yield return rig.StandAt(x, facing, 0.9f);
            Save(name, width, height);
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator Capture1Street()
        {
            yield return Shot("01_spawn", 4.2f, 1);
            yield return Shot("02_tavern", 13f, 1);
            yield return Shot("03_field_road", 30f, 1);
            yield return Shot("04_forge", 43.5f, 1);
            yield return Shot("04b_forge_anvil", 45.4f, 1);
            yield return Shot("04c_past_the_forge", 52f, 1);
            yield return Shot("05_church", 62f, 1);
            yield return Shot("06_gate", 72.4f, -1);
            yield return Shot("07_forge_1600p", 43.5f, 1, 2560, 1600);
        }

        [UnityTest]
        public IEnumerator Capture2Motion()
        {
            rig.Camera.aspect = 16f / 9f;
            yield return rig.StandAt(48f, 1, 0.6f);
            rig.Send(null, 1);
            yield return new WaitForSeconds(0.8f);
            Save("10_run");
            yield return rig.Tap(Key.Space, 1);
            yield return new WaitForSeconds(0.22f);
            Save("11_jump");
            rig.Send();
            yield return rig.StandAt(72f, 1, 0.6f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => Interaction.Current != null, 2f, "Did not reach the gate");
            yield return new WaitForSeconds(0.2f);
            Save("12_gate_prompt", overlays: true);
            yield return rig.Tap(Key.F, 1);
            for (int i = 0; i < 4; i++)
            {
                Save($"12_gate_{i}");
                yield return new WaitForSeconds(0.13f);
            }
            rig.Send();
            yield return rig.Arrive(VillageRig.Forest);
            rig.Camera.aspect = 16f / 9f;
            rig.Send(null, -1);
            yield return VillageRig.Until(() => Interaction.Current != null, 2f, "Did not reach the way back");
            rig.Send();
            yield return new WaitForSeconds(0.6f);
            Save("13_forest_prompt", overlays: true);
        }

        [UnityTest]
        public IEnumerator Capture3Doors()
        {
            foreach (var (name, x) in new[] { ("tavern", 12.8f), ("church", 64.9f) })
            {
                yield return Shot($"20_{name}_closed", x, 1);
                rig.Camera.aspect = 16f / 9f;
                yield return null;
                Save($"21_{name}_prompt", overlays: true);
                yield return rig.Tap(Key.F);
                for (int i = 0; i < 3; i++)
                {
                    yield return new WaitForSeconds(0.13f);
                    Save($"22_{name}_opening_{i}");
                }
                yield return new WaitForSeconds(0.6f);
                Save($"23_{name}_open");
                // From the side: the open leaf still has to cover the painted one.
                yield return Shot($"24_{name}_open_aside", x - 7f, 1);
            }
        }

        /// <summary>Every view with the original lights and with the stage lighting pass, for a comparison side by side.</summary>
        [UnityTest]
        public IEnumerator Capture5StageLighting()
        {
            var stage = StageLighting.Instance;
            Assert.IsNotNull(stage, "Run VillageStage.InstallLighting");
            rig.Camera.aspect = 16f / 9f;
            foreach (var (name, x, facing) in new[] { ("spawn", 4.2f, 1), ("tavern", 13f, 1), ("tavern_side", 21f, 1), ("field_road", 30f, 1),
                ("forge", 43.5f, 1), ("past_the_forge", 52f, 1), ("church", 62f, 1), ("gate", 72.4f, -1) })
            {
                yield return rig.StandAt(x, facing, 0.9f);
                foreach (bool on in new[] { false, true })
                {
                    stage.Apply(on);
                    yield return null;
                    yield return null;
                    Save($"40_{name}_{(on ? "stage" : "original")}");
                }
            }
            foreach (var (name, x) in new[] { ("tavern", 12.8f), ("church", 64.9f) })
            {
                yield return rig.StandAt(x, 1, 0.9f);
                yield return rig.Tap(Key.F);
                yield return new WaitForSeconds(0.9f);
                Save($"41_{name}_open_stage");
            }
        }

        [UnityTest]
        public IEnumerator Capture4Fire()
        {
            rig.Camera.aspect = 16f / 9f;
            yield return rig.StandAt(42f, 1, 0.9f);
            for (int i = 0; i < 16; i++)
            {
                Save($"30_fire_{i:00}");
                yield return new WaitForSeconds(0.1f);
            }
            for (int i = 0; i < 6; i++)
            {
                Save($"31_smoke_{i}");
                yield return new WaitForSeconds(0.8f);
            }
        }
    }
}
