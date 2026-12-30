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
    /// Explicit captures of the fallen trees for visual review. Writes PNGs to game/Recordings/Phase4B-FallenTrees/.
    /// Run via -testFilter AIGC.Tests.FallenTreesCaptureTests. The HUD is a screen overlay and not in them.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    [Explicit("Writes fallen trees captures"), Category("Capture")]
    public class FallenTreesCaptureTests
    {
        private readonly VillageRig rig = new();
        private string folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase4B-FallenTrees"));
            Directory.CreateDirectory(folder);
            yield return rig.Load(VillageRig.FallenTrees);
            rig.Camera.aspect = 16f / 9f;
        }

        [TearDown]
        public void TearDown()
        {
            rig.Camera.ResetAspect();
            rig.Unload();
        }

        private void Save(string name, int width = 1920, int height = 1080)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            var cam = rig.Camera;
            cam.targetTexture = target;
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = target });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            frame.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            Object.Destroy(target);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            Object.Destroy(frame);
        }

        private IEnumerator Shot(string name, float x, float ground, int facing = 1)
        {
            rig.Motor.Warp(new Vector2(x, ground + 0.84f));
            rig.Motor.Face(facing);
            yield return new WaitForSeconds(1.2f);
            Save(name);
        }

        [UnityTest]
        public IEnumerator Capture1Views()
        {
            yield return Shot("01_spawn", 3.4f, 0f);
            yield return Shot("02_first_gap", 8.4f, 0f);
            yield return Shot("03_first_trunk", 15f, 0.5f);
            yield return Shot("04_second_trunk", 24.6f, 1f);
            yield return Shot("05_far_bank", 33.8f, 1f);
            yield return Shot("06_east_end", 42f, 1f);
            yield return Shot("10_low_west", 10.4f, -2.6f, -1);
            yield return Shot("11_low_middle", 18f, -2.6f);
            yield return Shot("12_low_east", 28f, -2.6f);
            yield return Shot("13_hollow_dark", 7f, -2.6f, -1);
            yield return rig.Tap(Key.F);
            yield return new WaitForSeconds(0.5f);
            Save("14_hollow_lit");
            yield return Shot("15_hollow_closed_lit", 10.8f, -2.6f, -1);
        }

        [UnityTest]
        public IEnumerator Capture2Motion()
        {
            yield return Shot("20_before_leap", 22.4f, 1f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.X > 25.3f, 2f, "Did not reach the lip");
            yield return rig.Tap(Key.Space, 1);
            yield return new WaitForSeconds(0.3f);
            Save("21_leap");
            yield return rig.Tap(Key.K, 1);
            yield return new WaitForSeconds(0.08f);
            Save("22_dodge_over_the_gap");
            yield return VillageRig.Until(() => rig.Motor.Grounded, 2f, "Never landed");
            Save("23_landing");
            yield return new WaitForSeconds(0.6f);
            rig.Send();
            yield return new WaitForSeconds(0.5f);
            Save("24_fight");
        }

        [UnityTest]
        public IEnumerator Capture3OriginalLights()
        {
            StageLighting.Instance.Apply(false);
            yield return Shot("30_original_first_trunk", 15f, 0.5f);
            yield return Shot("31_original_far_bank", 35f, 1f);
            StageLighting.Instance.Apply(StageLighting.Preferred);
        }
    }
}
