using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The village street and the way between it and the forest: the painted layers fill the picture everywhere, the gate
    /// works in both directions without sending the player straight back, and nothing on the way out can leave the game
    /// stuck.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class VillageTests
    {
        private const float Gate = 75.6f, FromForestX = 72.4f, FromVillageX = 3f;
        // Edges of the open scenery in the painted street front.
        private const float TavernSide = 19.1f, ChurchSide = 60.5f;

        private readonly VillageRig rig = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return rig.Load();
        }

        [TearDown]
        public void TearDown()
        {
            if (PauseMenu.Instance != null)
                PauseMenu.Instance.Close();
            Time.timeScale = 1f;
            rig.Unload();
        }

        [UnityTest]
        public IEnumerator StartsInFrontOfTheTavernWithNothingToFight()
        {
            Assert.AreEqual(4.2f, rig.X, 0.1f);
            Assert.AreEqual(1, rig.Motor.Facing);
            Assert.IsTrue(rig.Motor.Grounded);
            Assert.IsEmpty(rig.Room.Encounters);
            Assert.IsNull(RoomTravel.Entry);
            StringAssert.Contains("gate", rig.Room.Objective);
            Assert.AreEqual(2, Object.FindObjectsByType<Bystander>(FindObjectsInactive.Exclude).Length);
            // The heroine is the only body on the street.
            Assert.AreEqual(1, Object.FindObjectsByType<Rigidbody2D>(FindObjectsInactive.Exclude).Length);

            rig.Send(null, 1);
            yield return new WaitForSeconds(1f);
            rig.Send();
            Assert.Greater(rig.X, 7f, "She walks past the notice board and its villager");
        }

        [UnityTest]
        public IEnumerator PaintingAndStreetFillThePictureFromEndToEnd([Values(16f / 10f, 16f / 9f, 21f / 9f)] float aspect)
        {
            rig.Camera.aspect = aspect;
            foreach (float x in new[] { 0.5f, 40f, 74.2f })
            {
                yield return rig.StandAt(x, 1, 1.2f);
                PictureIsFilled($"standing at {x}");
                yield return rig.Tap(Key.Space);
                for (int i = 0; i < 50; i++)
                {
                    yield return null;
                    PictureIsFilled($"jumping at {x}");
                }
            }
            rig.Camera.ResetAspect();
        }

        // Every corner of the picture must land on the painted street front or, below the kerb, on the street. The sky must
        // reach behind all of it, and the hills and fields wherever the street front is open.
        private void PictureIsFilled(string when)
        {
            Bounds front = Painted("Street front").bounds, street = Painted("Cobbled street").bounds, sky = Painted("Sky").bounds;
            foreach (var corner in new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one })
            {
                var ray = rig.Camera.ViewportPointToRay(corner);
                Vector3 hit = Meets(ray, front);
                bool onPainting = hit.y >= front.min.y;
                Bounds surface = front;
                if (!onPainting)
                {
                    hit = ray.GetPoint((street.center.y - ray.origin.y) / ray.direction.y);
                    surface = street;
                }
                Assert.AreEqual(corner.y > 0.5f, onPainting, $"Kerb outside the picture {when}");
                Assert.That(hit.x, Is.InRange(surface.min.x, surface.max.x), $"Side of the {surface} visible {when}");
                if (!onPainting)
                {
                    Assert.Greater(hit.z, street.min.z, $"Front of the street visible {when}");
                    continue;
                }
                Assert.Less(hit.y, front.max.y, $"Top of the painting visible {when}");
                hit = Meets(ray, sky);
                Assert.That(hit.x, Is.InRange(sky.min.x, sky.max.x), $"Side of the sky visible {when}");
                Assert.Less(hit.y, sky.max.y, $"Top of the sky visible {when}");
            }
            // Between the tavern and the church, up to the ends of the picture.
            foreach (string name in new[] { "Hills", "Fields" })
            {
                Bounds layer = Painted(name).bounds;
                foreach (float x in new[] { TavernSide, ChurchSide })
                {
                    float view = Mathf.Clamp01(rig.Camera.WorldToViewportPoint(new Vector3(x, 4f, front.center.z)).x);
                    float hit = Meets(rig.Camera.ViewportPointToRay(new Vector3(view, 0.5f)), layer).x;
                    Assert.That(hit, Is.InRange(layer.min.x, layer.max.x), $"Side of the {name} visible {when}");
                }
            }
        }

        private static Vector3 Meets(Ray ray, Bounds layer) => ray.GetPoint((layer.center.z - ray.origin.z) / ray.direction.z);

        private static MeshRenderer Painted(string name) =>
            Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Single(r => r.name == name);

        [UnityTest]
        public IEnumerator FartherLayersMoveSlowerAndTheForgeStandsWithTheStreet()
        {
            string[] layers = { "Sky", "Hills", "Fields", "Street front", "Forge picture" };
            float[] At() => layers.Select(n => rig.Camera.WorldToViewportPoint(Painted(n).bounds.center).x).ToArray();
            yield return rig.StandAt(30f, 1, 1.2f);
            float[] before = At();
            yield return rig.StandAt(45f, 1, 1.2f);
            float[] moved = At().Zip(before, (now, then) => then - now).ToArray();

            Assert.Greater(moved[3], 0.3f, "The street passes by");
            Assert.AreEqual(moved[3], moved[4], 0.01f, "The forge stands in the street");
            Assert.That(moved[2] / moved[3], Is.InRange(0.9f, 0.99f), "Fields");
            Assert.That(moved[1] / moved[3], Is.InRange(0.45f, 0.65f), "Hills");
            Assert.That(moved[0] / moved[3], Is.InRange(0.2f, 0.4f), "Sky");
            // Blended back to front, whatever their distance to the camera.
            int[] queues = layers.Select(n => Painted(n).sharedMaterial.renderQueue).ToArray();
            CollectionAssert.IsOrdered(queues);
            CollectionAssert.AllItemsAreUnique(queues);
        }

        [UnityTest]
        public IEnumerator GateLeadsToTheForestAndBackWithoutBouncing()
        {
            yield return rig.StandAt(Gate - 2.5f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.Motor.Leaving, 2f, "Did not leave through the gate");
            Assert.IsTrue(RoomTravel.Busy);
            Assert.IsFalse(rig.Player.enabled, "No strikes on the way out");
            float x = rig.X;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(x, rig.X, 0.15f, "The body waits while the visual walks on");
            Assert.Greater(rig.Motor.Visual.position.z, 0.8f, "She walks into the arch");
            // Held through the fade, as a player would.
            yield return rig.Arrive(VillageRig.Forest);
            Assert.AreEqual(1, rig.Motor.Facing);
            rig.Send();
            yield return StaysIn(VillageRig.Forest, FromVillageX);

            rig.Send(null, -1);
            yield return VillageRig.Until(() => rig.Motor.Leaving, 3f, "Did not leave the forest");
            yield return rig.Arrive(VillageRig.Village);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.Less(rig.X, FromForestX + 0.1f, "She keeps walking away from the gate");
            rig.Send();
            yield return StaysIn(VillageRig.Village, FromForestX);

            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.Motor.Leaving, 3f, "Did not leave a second time");
            yield return rig.Arrive(VillageRig.Forest);
            rig.Send();
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }

        private IEnumerator StaysIn(string scene, float entry)
        {
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(scene, rig.Scene);
            Assert.IsFalse(RoomTravel.Busy, "Sent straight back");
            Assert.IsFalse(rig.Motor.Leaving);
            Assert.IsTrue(rig.Player.enabled);
            Assert.IsTrue(rig.Motor.Grounded);
            // The key stays down until the picture is clear, so she may have walked a few metres already.
            Assert.AreEqual(entry, rig.X, 5f);
            Assert.AreEqual(0f, rig.Motor.Visual.localPosition.z, 0.05f);
            Assert.AreEqual(0f, RoomTravel.Instance.Cover);
        }

        [UnityTest]
        public IEnumerator RetryKeepsTheEntryAndSwitchingRoomsForgetsIt()
        {
            RoomTravel.Instance.Go(VillageRig.Village, "From the forest");
            yield return VillageRig.Until(() => !RoomTravel.Busy, 5f, "Did not arrive");
            yield return rig.Find();
            Assert.AreEqual(FromForestX, rig.X, 0.1f);

            yield return rig.StandAt(50f);
            SessionControls.Retry();
            yield return null;
            yield return null;
            yield return rig.Find();
            Assert.AreEqual(VillageRig.Village, rig.Scene);
            Assert.AreEqual(FromForestX, rig.X, 0.1f);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.AreEqual(FromForestX, rig.Motor.Spawn.position.x, 0.01f, "A fall brings her back here too");

            // The runner's own scene is in the build list too, and staying in it starts a second run of all tests. When it
            // comes after the village, switch from the forest instead.
            int next = (SceneManager.GetActiveScene().buildIndex + 1) % SceneManager.sceneCountInBuildSettings;
            if (!SceneUtility.GetScenePathByBuildIndex(next).StartsWith("Assets/_Project/Scenes/"))
            {
                RoomTravel.Instance.Go(VillageRig.Forest, "From the village");
                yield return rig.Arrive(VillageRig.Forest);
            }
            string before = rig.Scene;
            Assert.IsNotNull(RoomTravel.Entry);
            SessionControls.SwitchRoom();
            yield return VillageRig.Until(() => rig.Scene != before, 2f, "Did not switch");
            Assert.IsNull(RoomTravel.Entry);
        }

        [UnityTest]
        public IEnumerator GateWaitsForAStrikeADodgeAndAJump()
        {
            yield return rig.StandAt(50f);
            yield return rig.Tap(Key.J);
            yield return VillageRig.Until(() => !rig.Player.Chain.Idle, 0.5f, "No strike");
            rig.Motor.Warp(new Vector2(Gate, rig.Body.position.y));
            yield return LeavesOnlyAfter(() => !rig.Player.Chain.Idle, "during a strike");

            yield return rig.Load();
            yield return rig.StandAt(50f);
            yield return rig.Tap(Key.K);
            yield return VillageRig.Until(() => rig.Player.Dodge.Busy, 0.5f, "No dodge");
            rig.Motor.Warp(new Vector2(Gate - 0.3f, rig.Body.position.y));
            yield return LeavesOnlyAfter(() => rig.Player.Dodge.Busy, "during a dodge");

            yield return rig.Load();
            // A real jump into the gate. A warp into the air would keep the old ground contact for one physics step.
            yield return rig.StandAt(Gate - 1.6f);
            yield return rig.Tap(Key.Space, 1);
            yield return VillageRig.Until(() => !rig.Motor.Grounded, 0.5f, "No jump");
            bool overGate = false;
            yield return LeavesOnlyAfter(() =>
            {
                overGate |= !rig.Motor.Grounded && rig.X > Gate;
                return !rig.Motor.Grounded;
            }, "in the air");
            Assert.IsTrue(overGate, "The jump did not cross the gate");
        }

        private IEnumerator LeavesOnlyAfter(System.Func<bool> busy, string when)
        {
            int frames = 0;
            while (busy())
            {
                Assert.IsFalse(rig.Motor.Leaving, $"Left {when}");
                Assert.Less(++frames, 200);
                yield return null;
            }
            Assert.Greater(frames, 1, $"The case {when} did not happen");
            yield return VillageRig.Until(() => rig.Motor.Leaving, 1f, $"Never left after waiting {when}");
            yield return rig.Arrive(VillageRig.Forest);
        }

        [UnityTest]
        public IEnumerator ExitToAMissingRoomDoesNothing()
        {
            Object.FindAnyObjectByType<RoomExit>().Destination = "NoSuchRoom";
            yield return rig.StandAt(Gate - 2f);
            rig.Send(null, 1);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(rig.Motor.Leaving);
            Assert.IsFalse(RoomTravel.Busy);
            Assert.That(rig.X, Is.InRange(Gate, 76.7f), "The end wall stops her");
            rig.Send(null, -1);
            yield return new WaitForSeconds(0.5f);
            rig.Send();
            Assert.Less(rig.X, Gate, "She can walk back");
        }

        [UnityTest]
        public IEnumerator RetrySwitchAndPauseDuringTheFadeAreSafe()
        {
            yield return rig.StandAt(Gate - 1.5f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.Motor.Leaving, 2f, "Did not leave");
            rig.Send();
            yield return null;
            SessionControls.Retry();
            SessionControls.SwitchRoom();
            Assert.IsFalse(RoomTravel.Instance.Go(VillageRig.Village, "From the forest"), "One way at a time");
            PauseMenu.Instance.Open();
            yield return null;
            Assert.AreEqual(VillageRig.Village, rig.Scene);
            Assert.IsTrue(RoomTravel.Busy);
            for (int i = 0; i < 10; i++)
                yield return null;
            PauseMenu.Instance.Close();
            yield return rig.Arrive(VillageRig.Forest);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(FromVillageX, rig.X, 0.2f);
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }

        [UnityTest]
        public IEnumerator PauseHeldOpenThroughTheWholeFadeStillArrives()
        {
            yield return rig.StandAt(Gate - 1.5f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.Motor.Leaving, 2f, "Did not leave");
            rig.Send();
            PauseMenu.Instance.Open();
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((rig.Scene != VillageRig.Forest || RoomTravel.Busy) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(VillageRig.Forest, rig.Scene);
            PauseMenu.Instance.Close();
            yield return rig.Arrive(VillageRig.Forest);
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }
    }
}
