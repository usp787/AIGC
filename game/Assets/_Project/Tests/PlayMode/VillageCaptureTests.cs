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
    /// Run via -testFilter AIGC.Tests.VillageCaptureTests. The HUD and the fade are screen overlays and not in them.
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

        private void Save(string name, int width = 1920, int height = 1080)
        {
            var frame = Grab(width, height);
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
            yield return VillageRig.Until(() => rig.Motor.Leaving, 2f, "Did not leave through the gate");
            for (int i = 0; i < 4; i++)
            {
                Save($"12_gate_{i}");
                yield return new WaitForSeconds(0.13f);
            }
            rig.Send();
        }
    }
}
