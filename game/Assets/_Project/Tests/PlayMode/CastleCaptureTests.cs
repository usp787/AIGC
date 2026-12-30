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
    /// Explicit captures of the rooms from the shrine to the chapel for visual review. Writes PNGs to
    /// game/Recordings/Phase4C-Castle/. Run via -testFilter AIGC.Tests.CastleCaptureTests. The HUD is a screen overlay and
    /// not in them.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    [Explicit("Writes castle captures"), Category("Capture")]
    public class CastleCaptureTests
    {
        private readonly VillageRig rig = new();
        private string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase4C-Castle"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown() => rig.Unload();

        private IEnumerator Open(string scene)
        {
            yield return rig.Load(scene);
            rig.Camera.aspect = 16f / 9f;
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

        private IEnumerator Shot(string name, float x, int facing = 1, float ground = 0f)
        {
            rig.Motor.Warp(new Vector2(x, ground + 0.84f));
            rig.Motor.Face(facing);
            yield return new WaitForSeconds(1f);
            Save(name);
        }

        private IEnumerator Wide(string name, float x)
        {
            rig.Camera.aspect = 21f / 9f;
            rig.Motor.Warp(new Vector2(x, 0.84f));
            yield return new WaitForSeconds(0.6f);
            Save(name, 2520, 1080);
            rig.Camera.aspect = 16f / 9f;
        }

        [UnityTest]
        public IEnumerator Capture1Gate()
        {
            yield return Open(VillageRig.Gate);
            yield return Shot("01_gate_spawn", 3.4f);
            yield return Shot("02_gate_near", 12f);
            yield return Shot("03_gate_closer", 17f);
            yield return Shot("04_gate_front", 26f);
            yield return Shot("05_gate_east", 46f, -1);
            yield return Shot("07_gate_beside", 38f, -1);
            yield return Wide("06_gate_wide", 26f);
        }

        [UnityTest]
        public IEnumerator Capture2Opening()
        {
            yield return Open(VillageRig.Gate);
            yield return rig.StandAt(26.5f, 1, 1f);
            yield return rig.Tap(Key.F);
            float shown = 0f;
            foreach (float at in new[] { 0.7f, 1.4f, 2.2f, 2.7f, 3.2f, 3.6f })
            {
                yield return new WaitForSeconds(at - shown);
                shown = at;
                Save($"1{(int)(at * 10f):00}_opening");
            }
            yield return VillageRig.Until(() => rig.Scene == VillageRig.Hall && !RoomTravel.Busy, 6f, "Did not arrive");
            yield return rig.Find(0f);
            rig.Camera.aspect = 16f / 9f;
            yield return new WaitForSeconds(0.8f);
            Save("150_hall_arrived");
        }

        [UnityTest]
        public IEnumerator Capture3Hall()
        {
            yield return Open(VillageRig.Hall);
            yield return Shot("20_hall_middle", 18f);
            yield return Shot("21_hall_west", 4f);
            yield return Shot("22_hall_between", 10f);
            yield return Shot("23_hall_east", 33.4f, -1);
            yield return Shot("26_hall_east_end", 35.2f);
            yield return Wide("24_hall_wide", 18f);
            yield return Wide("25_hall_wide_west", 3f);
        }

        [UnityTest]
        public IEnumerator Capture5Saint()
        {
            yield return Open(VillageRig.Hall);
            yield return rig.StandAt(17f, 1, 1f);
            Save("200_saint");
            yield return rig.Tap(Key.F);
            float shown = 0f;
            foreach (float at in new[] { 0.5f, 1f, 1.7f, 2.2f, 2.7f, 3.8f })
            {
                yield return new WaitForSeconds(at - shown);
                shown = at;
                Save($"2{(int)(at * 10f):00}_saint");
            }
        }

        [UnityTest]
        public IEnumerator Capture6Shrine()
        {
            yield return Open(VillageRig.Shrine);
            yield return Shot("40_shrine_west", 3.4f);
            yield return Shot("41_shrine", 13.2f);
            yield return Shot("42_shrine_east", 26.6f, -1);
            yield return Wide("43_shrine_wide", 15f);
            yield return rig.StandAt(13.4f, 1, 1f);
            yield return rig.Tap(Key.F);
            float shown = 0f;
            foreach (float at in new[] { 0.6f, 1.1f, 1.5f, 3f })
            {
                yield return new WaitForSeconds(at - shown);
                shown = at;
                Save($"44_shrine_{(int)(at * 10f):00}");
            }
            yield return rig.Tap(Key.F);
            yield return new WaitForSeconds(1.5f);
            Save("45_shrine_lit");
        }

        [UnityTest]
        public IEnumerator Capture7Overlook()
        {
            yield return Open(VillageRig.Overlook);
            yield return Shot("50_overlook_west", 3.4f);
            yield return Shot("51_overlook_bridge", 14f);
            yield return Shot("52_overlook_end", 23f);
            yield return Shot("53_overlook_fallen", 25.5f, 1, -1.5f);
            yield return Shot("54_overlook_path", 34f, 1, -4.4f);
            yield return Shot("55_overlook_back", 29.3f, -1, -2.95f);
            yield return Shot("56_overlook_east", 45f, 1, -4.4f);
            yield return Shot("61_overlook_stone_1", 31.25f, 1, 0.1f);
            yield return Shot("62_overlook_stone_2", 35.9f, 1, 1.3f);
            yield return Shot("63_overlook_stone_3", 40.15f, 1, 0.7f);
            yield return Shot("64_overlook_gate", 46.6f, -1, 1.9f);
            yield return Wide("57_overlook_wide", 22f);
            yield return rig.StandAt(22.8f, 1, 1f);
            yield return rig.Tap(Key.F);
            yield return new WaitForSeconds(1.2f);
            Save("58_overlook_12");
            yield return new WaitForSeconds(1.8f);
            Save("59_overlook_shown");
            rig.Camera.aspect = 21f / 9f;
            yield return new WaitForSeconds(0.3f);
            Save("60_overlook_shown_wide", 2520, 1080);
            rig.Camera.aspect = 16f / 9f;
        }

        [UnityTest]
        public IEnumerator Capture8Gallery()
        {
            yield return Open(VillageRig.Gallery);
            yield return Shot("70_gallery_west", 2.6f);
            yield return Shot("71_gallery_bay", 10.6f);
            yield return Shot("72_gallery_niche", 20f);
            yield return Shot("73_gallery_middle", 26.5f);
            yield return Shot("74_gallery_light", 37.4f, -1);
            yield return Shot("75_gallery_east", 50.4f, -1);
            yield return Wide("76_gallery_wide", 26.5f);
            yield return Wide("77_gallery_wide_west", 2f);
            yield return Wide("78_gallery_wide_east", 52f);
        }

        [UnityTest]
        public IEnumerator Capture9Chapel()
        {
            yield return Open(VillageRig.Chapel);
            yield return Shot("80_chapel_west", 2.6f);
            yield return Shot("81_chapel_edge", 9.2f);
            yield return Shot("82_chapel_middle", 12.4f);
            yield return Shot("83_chapel_east", 26f, -1);
            yield return Wide("84_chapel_wide", 13f);
            yield return Wide("85_chapel_wide_west", 2f);
            yield return rig.StandAt(12.4f, 1, 1f);
            yield return rig.Tap(Key.F);
            float shown = 0f;
            foreach (float at in new[] { 0.6f, 1.1f, 1.8f, 2.6f, 4.2f, 7.5f })
            {
                yield return new WaitForSeconds(at - shown);
                shown = at;
                Save($"86_chapel_{(int)(at * 10f):00}");
            }
        }

        [UnityTest]
        public IEnumerator Capture4Back()
        {
            yield return Open(VillageRig.Hall);
            yield return rig.WalkOut(-1);
            rig.Send();
            yield return new WaitForSeconds(0.15f);
            Save("30_hall_walk_out");
            yield return VillageRig.Until(() => rig.Scene == VillageRig.Gate && !RoomTravel.Busy, 6f, "Did not arrive");
            yield return rig.Find(0f);
            rig.Camera.aspect = 16f / 9f;
            yield return new WaitForSeconds(0.3f);
            Save("31_gate_return");
            yield return Open(VillageRig.FallenTrees);
            rig.Motor.Warp(new Vector2(43f, 1.84f));
            yield return new WaitForSeconds(1f);
            Save("32_fallen_trees_east");
        }
    }
}
