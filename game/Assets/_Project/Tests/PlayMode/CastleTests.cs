using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The great gate and the entrance hall: the way from the forest into the hall and back, the opening of the gate, which
    /// is closed again on every visit, and the camera, which follows her as usual until the key asks for more.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class CastleTests
    {
        private const float GateX = 27f, HallAxis = 18f, HallEntry = 2.6f;
        private readonly VillageRig rig = new();

        [TearDown]
        public void TearDown() => rig.Unload();

        private static GreatGate TheGate => Object.FindAnyObjectByType<GreatGate>();
        private static RevealCamera View => Object.FindAnyObjectByType<RevealCamera>();
        private static CombatHud Hud => Object.FindAnyObjectByType<CombatHud>();
        private static string Prompt => Interaction.Current != null ? Interaction.Current.Prompt : null;
        private static Bounds Picture(string name) => Object.FindObjectsByType<MeshRenderer>().Single(r => r.name == name).bounds;

        private IEnumerator OpenAndEnter()
        {
            yield return rig.StandAt(GateX, 1, 0.3f);
            Assert.AreEqual("Open the gate", Prompt);
            yield return rig.Tap(Key.F);
            yield return rig.Arrive(VillageRig.Hall);
        }

        /// <summary>Height of the heroine in the picture.</summary>
        private float Size()
        {
            Vector3 feet = rig.Body.position + Vector2.down * 0.82f;
            return rig.Camera.WorldToViewportPoint(feet + Vector3.up * 1.7f).y - rig.Camera.WorldToViewportPoint(feet).y;
        }

        private void AssertInPicture(Bounds thing, string message)
        {
            Vector3 low = rig.Camera.WorldToViewportPoint(thing.min), high = rig.Camera.WorldToViewportPoint(thing.max);
            Assert.That(low.x, Is.InRange(0f, 1f), message);
            Assert.That(high.x, Is.InRange(0f, 1f), message);
            Assert.Less(high.y, 1f, message);
        }

        [UnityTest]
        public IEnumerator TheRoadLeadsFromTheForestThroughTheGateIntoTheHallAndBack()
        {
            yield return rig.Load(VillageRig.FallenTrees);
            rig.Motor.Warp(new Vector2(44f, 1.84f));
            rig.Motor.Face(1);
            yield return new WaitForSeconds(0.2f);
            yield return rig.WalkOut(1);
            rig.Send();
            yield return rig.Arrive(VillageRig.Gate);
            Assert.AreEqual(3.4f, rig.X, 0.1f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(VillageRig.Gate, rig.Scene, "No bounce back");

            var gate = TheGate;
            Assert.AreEqual(0f, gate.Swing);
            yield return rig.StandAt(GateX, 1, 0.3f);
            Assert.AreEqual("Open the gate", Prompt);
            yield return rig.Tap(Key.F);
            Assert.IsTrue(rig.Motor.Leaving, "She waits for the gate");
            Vector3 stood = rig.Motor.Visual.position;
            yield return new WaitForSeconds(gate.Pause - 0.2f);
            Assert.AreEqual(0f, gate.Swing, "The leaves wait for the camera");
            yield return VillageRig.Until(() => gate.Swing > 0.5f, 3f, "The gate stays closed");
            Assert.IsFalse(RoomTravel.Busy, "The picture stays until she walks in");
            Assert.AreEqual(0f, Vector3.Distance(stood, rig.Motor.Visual.position), 0.01f, "She walked before the gate was open");
            yield return VillageRig.Until(() => RoomTravel.Busy, 2f, "She never walks in");
            Assert.Greater(rig.Motor.Visual.position.z, 1f);

            // Into the hall from the left, and out of it to the left.
            yield return rig.Arrive(VillageRig.Hall);
            Assert.AreEqual(HallEntry, rig.X, 0.05f);
            Assert.AreEqual(1, rig.Motor.Facing);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(VillageRig.Hall, rig.Scene, "No bounce back");
            yield return rig.WalkOut(-1);
            rig.Send();
            yield return rig.Arrive(VillageRig.Gate);
            Assert.AreEqual(GateX, rig.X, 0.05f);
            Assert.AreEqual(-1, rig.Motor.Facing, "The forest is on the left");
            Assert.AreEqual(0f, TheGate.Swing, "The gate has closed behind her");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(VillageRig.Gate, rig.Scene);
            Assert.AreEqual(0f, TheGate.Swing, "It opens for the key alone");

            yield return rig.StandAt(1.6f, -1, 0.3f); // Until the label of the gate has faded.
            yield return rig.WalkOut(-1);
            rig.Send();
            yield return rig.Arrive(VillageRig.FallenTrees);
            Assert.AreEqual(43f, rig.X, 0.1f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(VillageRig.FallenTrees, rig.Scene, "No bounce back");
            Assert.IsFalse(rig.Room.Encounters.Any(e => e.Engaged), "Nobody waits for her there");

            // Whoever left through the forest also finds it closed.
            yield return rig.StandAt(44f);
            yield return rig.WalkOut(1);
            rig.Send();
            yield return rig.Arrive(VillageRig.Gate);
            Assert.AreEqual(0f, TheGate.Swing);
        }

        [UnityTest]
        public IEnumerator TheCameraStaysCloseUntilTheGateOpensAndThenShowsAllOfIt()
        {
            yield return rig.Load(VillageRig.FallenTrees);
            rig.Camera.aspect = 16f / 9f;
            yield return rig.StandAt(43f, -1, 0.3f);
            float usual = Size();
            rig.Unload();
            yield return rig.Load(VillageRig.Gate);
            rig.Camera.aspect = 16f / 9f;
            var gate = Picture("Great gate");
            // On foot, so the whole way counts and not only its end.
            rig.Send(null, 1);
            while (rig.X < GateX)
            {
                yield return null;
                Assert.AreEqual(0f, View.Share, $"The camera draws back at {rig.X}");
                Assert.AreEqual(usual, Size(), usual * 0.12f, $"She is as large as in the forest at {rig.X}");
                Assert.That(rig.Camera.WorldToViewportPoint(rig.Body.position).x, Is.InRange(0.08f, 0.92f), $"She leaves the picture at {rig.X}");
            }
            rig.Send();
            yield return new WaitForSeconds(1f);
            Assert.Greater(rig.Camera.WorldToViewportPoint(gate.max).y, 1.2f, "It towers over the picture");

            var opening = TheGate;
            yield return rig.Tap(Key.F);
            float share = 0f;
            while (opening.Swing < 0.5f)
            {
                yield return null;
                Assert.GreaterOrEqual(View.Share, share - 1e-3f);
                share = View.Share;
            }
            Assert.IsTrue(View.Arrived);
            Assert.AreEqual(0f, Hud.Alpha, "The hint would cover the spire");
            AssertInPicture(gate, "The whole gate, from pier to pier and up to the tip of the spire");
            Assert.AreEqual(0.5f, rig.Camera.WorldToViewportPoint(gate.center).x, 0.03f, "In the middle");
            Assert.Less(Size(), usual / 1.8f, "Beside the gate she is small");
            rig.Camera.ResetAspect();
            yield return rig.Arrive(VillageRig.Hall);
            Assert.AreEqual(0f, View.Share, "The hall starts with the usual picture");
            Assert.AreEqual(1f, Hud.Alpha);
        }

        [UnityTest]
        public IEnumerator RetryDuringTheOpeningClosesTheGateAndFreesHer()
        {
            yield return rig.Load(VillageRig.Gate);
            yield return rig.StandAt(GateX, 1, 0.3f);
            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => TheGate.Swing > 0.2f, 3f, "The gate stays closed");
            yield return rig.Tap(Key.R);
            yield return new WaitForSeconds(0.3f);
            yield return rig.Find();
            Assert.AreEqual(VillageRig.Gate, rig.Scene);
            Assert.AreEqual(0f, TheGate.Swing, "It is closed again");
            Assert.AreEqual(0f, View.Share);
            Assert.AreEqual(3.4f, rig.X, 0.1f);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.X > 6f, 1.5f, "She cannot walk");
            rig.Send();
            yield return OpenAndEnter();

            // A retry in the hall brings her back to its left end.
            yield return rig.StandAt(30f, 1, 0.2f);
            yield return rig.Tap(Key.R);
            yield return new WaitForSeconds(0.3f);
            yield return rig.Find();
            Assert.AreEqual(VillageRig.Hall, rig.Scene);
            Assert.AreEqual(HallEntry, rig.X, 0.05f);
        }

        [UnityTest]
        public IEnumerator TheKeyLetsTheCameraRiseAlongTheSaint()
        {
            yield return rig.Load(VillageRig.Hall);
            rig.Camera.aspect = 16f / 9f;
            Bounds saint = Picture("Saint");
            // Walking past her changes nothing.
            rig.Send(null, 1);
            while (rig.X < HallAxis - 1f)
            {
                yield return null;
                Assert.AreEqual(0f, View.Share, $"The camera moves by itself at {rig.X}");
            }
            rig.Send();
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual("Look at the saint", Prompt);
            Assert.Greater(rig.Camera.WorldToViewportPoint(saint.max).y, 1f, "Her hand is still out of the picture");
            float ground = View.transform.position.y;
            Assert.Greater(ground, 0f);

            // With the direction held, as someone who presses the key on the run.
            yield return rig.Tap(Key.F, 1);
            float stood = rig.X, centre = LookedAt(saint.center.z), lowest = centre;
            bool rising = false;
            while (!View.Arrived)
            {
                yield return null;
                Assert.AreEqual(stood, rig.X, 0.02f, "She stands still");
                Assert.AreEqual(View.Arrived ? "Look away" : "", Prompt, "Nothing covers the picture on the way");
                float height = LookedAt(saint.center.z);
                if (rising)
                    Assert.GreaterOrEqual(height, centre - 1e-3f, "Once it rises, it never sinks");
                rising |= height > centre + 1e-4f;
                centre = height;
                lowest = Mathf.Min(lowest, height);
            }
            rig.Send();
            Assert.Greater(centre - lowest, 2f, "From below up to her");
            Assert.AreEqual(0f, Hud.Alpha, "The hint would cover her hand");
            AssertInPicture(saint, "The whole statue with her raised hand");
            Assert.GreaterOrEqual(rig.Camera.WorldToViewportPoint(rig.Body.position + Vector2.down * 0.82f).y, 0f, "And the heroine below");
            Assert.AreEqual(0.5f, rig.Camera.WorldToViewportPoint(new Vector3(HallAxis, 1f, saint.center.z)).x, 0.01f);
            rig.Camera.ResetAspect();

            // The same key ends it.
            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back");
            Assert.AreEqual("Look at the saint", Prompt);
            Assert.IsFalse(rig.Motor.InputLocked);
            yield return null;
            Assert.AreEqual(1f, Hud.Alpha);
        }

        /// <summary>Height of the point in the middle of the picture, at a depth.</summary>
        private float LookedAt(float z)
        {
            var at = rig.Camera.transform;
            return at.position.y + at.forward.y / at.forward.z * (z - at.position.z);
        }

        [UnityTest]
        public IEnumerator AStepOrTheKeyEndsTheLookAtTheSaintAtAnyTime()
        {
            yield return rig.Load(VillageRig.Hall);
            rig.AddPad();
            yield return rig.StandAt(HallAxis + 1f, -1, 0.3f);
            // B looks and looks away, and never dodges here.
            yield return rig.TapB();
            Assert.IsTrue(View.Reveal);
            yield return new WaitForSeconds(0.8f);
            Assert.That(View.Share, Is.InRange(0.1f, 0.99f), "On the way");
            yield return rig.TapB();
            Assert.IsFalse(View.Reveal);
            Assert.IsFalse(rig.Motor.Dashing);
            Assert.AreEqual(HallAxis + 1f, rig.X, 0.02f);
            Assert.IsFalse(rig.Motor.InputLocked, "She can walk while the camera comes back");
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back from halfway");

            // Once she has seen the statue, a step is enough.
            yield return rig.TapB();
            yield return VillageRig.Until(() => View.Arrived && View.Share >= 1f, 5f, "The camera never arrives");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(View.Reveal, "It stays as long as she stands there");
            rig.Send(null, 1);
            yield return VillageRig.Until(() => !View.Reveal, 0.5f, "The step does not end it");
            yield return VillageRig.Until(() => rig.X > HallAxis + 5f, 1.5f, "She cannot walk away");
            rig.Send();
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back");

            // A dodge on the way breaks out, too.
            yield return rig.StandAt(HallAxis, 1, 0.3f);
            yield return rig.Tap(Key.F);
            yield return new WaitForSeconds(0.5f);
            yield return rig.Tap(Key.K);
            yield return VillageRig.Until(() => !View.Reveal, 0.5f, "The dodge does not end it");
            Assert.IsFalse(rig.Motor.InputLocked);
        }

        [UnityTest]
        public IEnumerator BothRoomsEndAtTheirWalls()
        {
            foreach (var (scene, east) in new[] { (VillageRig.Gate, 47f), (VillageRig.Hall, 34.2f) })
            {
                yield return rig.Load(scene);
                yield return rig.StandAt(east - 2f);
                rig.Send(null, 1);
                yield return new WaitForSeconds(0.8f);
                Assert.That(rig.X, Is.InRange(east - 0.8f, east), scene);
                Assert.IsTrue(rig.Motor.Grounded);
                rig.Unload();
            }
            yield return rig.Load(VillageRig.Hall);
        }
    }
}
